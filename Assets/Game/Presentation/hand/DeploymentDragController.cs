using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Перетаскивание юнитов в фазе закупки:
 *   - карточки из руки на клетку поля (начинается из HandCardView);
 *   - уже выставленных юнитов между клетками (ЛКМ / тач по клетке со своим юнитом);
 *   - выставленного юнита обратно в руку (отпустить над зоной "Вернуть в руку").
 * Во время перетаскивания показывается полупрозрачный "призрак" юнита и подсветка клетки:
 * зелёная — поставить можно, красная — клетка занята или чужая.
 * Сама проверка и изменение состояния делаются симуляцией по командам PlaceUnit / MoveUnit.
 */
public sealed class DeploymentDragController : MonoBehaviour {
    [SerializeField] private Color validColor = new Color(0.35f, 1f, 0.45f, 0.95f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.3f, 0.3f, 0.95f);
    [SerializeField] private float ghostAlpha = 0.6f;
    [SerializeField] private float highlightLineWidth = 0.15f;
    [SerializeField] private int ghostSortingOrder = 1000;
    [SerializeField] private int highlightSortingOrder = -50;

    private enum DragSource {
        None,
        Card,
        Field,
    }

    private Simulation _simulation;
    private PlayerInputController _input;
    private HandView _hand;
    private Camera _camera;

    private Transform _ghostRoot;
    private SpriteRenderer _ghost;
    private LineRenderer _highlight;

    private DragSource _source = DragSource.None;
    private ConfigId _cardConfigId;
    private int _unitId;

    public bool IsDragging => _source != DragSource.None;
    public bool IsCardDragging => _source == DragSource.Card;
    public bool IsFieldDragging => _source == DragSource.Field;
    // Последняя позиция указателя при перетаскивании (для подсветки зоны возврата)
    public Vector2 PointerPosition { get; private set; }

    public void SetHandView(HandView hand) {
        _hand = hand;
    }

    private bool IsOverReturnZone(Vector2 screenPosition) {
        return _source == DragSource.Field && _hand != null && _hand.IsOverReturnZone(screenPosition);
    }

    private Frame Frame => _simulation.Frame;
    private Team LocalTeam => Frame.LocalPlayerTeam();

    public void Initialize(Simulation simulation, PlayerInputController input) {
        _simulation = simulation;
        _input = input;
        CreateGhost();
        CreateHighlight();
    }

    public bool CanStartDrag => _simulation != null && Frame.IsBuyPhase && !IsDragging;

    // ---------- Карточки из руки ----------

    public bool BeginCardDrag(ConfigId unitConfigId, Vector2 screenPosition) {
        if (!CanStartDrag) return false;

        var config = Frame.FindConfig<UnitConfig>(unitConfigId);
        if (config == null) return false;

        _source = DragSource.Card;
        _cardConfigId = unitConfigId;
        _unitId = 0;
        ShowGhost(config);
        UpdateDrag(screenPosition);
        return true;
    }

    public void UpdateDrag(Vector2 screenPosition) {
        if (!IsDragging) return;
        PointerPosition = screenPosition;

        if (!TryScreenToGround(screenPosition, out var ground)) {
            _highlight.enabled = false;
            return;
        }

        if (IsOverReturnZone(screenPosition)) {
            SetGhostPosition(ground);
            _highlight.enabled = false;
        } else if (Frame.Grid.TryWorldToCell(ground, out var cell)) {
            var center = Frame.Grid.CellCenter(cell);
            SetGhostPosition(center);
            ShowHighlight(cell, IsValidTarget(cell));
        } else {
            SetGhostPosition(ground);
            _highlight.enabled = false;
        }
    }

    public void EndDrag(Vector2 screenPosition) {
        if (!IsDragging) return;

        if (Frame.IsBuyPhase && IsOverReturnZone(screenPosition)) {
            _input.SendInput(new PlayerInput.ReturnUnit(_unitId));
            CancelDrag();
            return;
        }

        if (Frame.IsBuyPhase && TryScreenToGround(screenPosition, out var ground) &&
            Frame.Grid.TryWorldToCell(ground, out var cell) && IsValidTarget(cell)) {
            if (_source == DragSource.Card) {
                _input.SendInput(new PlayerInput.PlaceUnit(_cardConfigId, cell));
            } else if (_source == DragSource.Field) {
                _input.SendInput(new PlayerInput.MoveUnit(_unitId, cell));
            }
        }

        CancelDrag();
    }

    public void CancelDrag() {
        _source = DragSource.None;
        _unitId = 0;
        if (_ghost != null) _ghost.enabled = false;
        if (_highlight != null) _highlight.enabled = false;
    }

    // ---------- Юниты на поле ----------

    private void Update() {
        if (_simulation == null) return;

        if (IsDragging && !Frame.IsBuyPhase) {
            // Началась фаза боя — перетаскивание прерывается
            CancelDrag();
            return;
        }

#if ENABLE_INPUT_SYSTEM
        var pointer = Pointer.current;
        if (pointer == null) return;
        var position = pointer.position.ReadValue();

        if (_source == DragSource.Field) {
            if (pointer.press.wasReleasedThisFrame || !pointer.press.isPressed) {
                EndDrag(position);
            } else {
                UpdateDrag(position);
            }

            return;
        }

        if (!pointer.press.wasPressedThisFrame || !CanStartDrag) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        if (AiDebugMenu.IsPointerOver(position)) return;

        TryBeginFieldDrag(position);
#endif
    }

    private void TryBeginFieldDrag(Vector2 screenPosition) {
        if (!TryScreenToGround(screenPosition, out var ground)) return;
        if (!Frame.Grid.TryWorldToCell(ground, out var cell)) return;
        if (!UnitDeployUtility.TryFindUnitAtCell(Frame, LocalTeam, cell, out var unit)) return;

        var config = Frame.FindConfig<UnitConfig>(unit.ConfigId);
        if (config == null) return;

        _source = DragSource.Field;
        _unitId = unit.Id;
        ShowGhost(config);
        UpdateDrag(screenPosition);
    }

    private bool IsValidTarget(GridCoord cell) {
        var ignoreId = _source == DragSource.Field ? _unitId : 0;
        return UnitDeployUtility.CanDeploy(Frame, LocalTeam, cell, ignoreId);
    }

    // ---------- Визуал ----------

    private bool TryScreenToGround(Vector2 screenPosition, out Vector2 ground) {
        if (_camera == null) _camera = Camera.main;
        return WorldSpace.TryScreenToGround(_camera, screenPosition, out ground);
    }

    private void CreateGhost() {
        // Корень-билборд в точке на земле, спрайт — дочерний со смещением как в префабе юнита
        var root = new GameObject("DragGhost");
        root.transform.SetParent(transform, false);
        Billboard.Ensure(root);
        _ghostRoot = root.transform;

        var spriteObject = new GameObject("Sprite");
        spriteObject.transform.SetParent(_ghostRoot, false);
        _ghost = spriteObject.AddComponent<SpriteRenderer>();
        _ghost.sortingOrder = ghostSortingOrder;
        _ghost.enabled = false;
    }

    private void ShowGhost(UnitConfig config) {
        var source = config.prefab != null ? config.prefab.GetComponentInChildren<SpriteRenderer>() : null;
        if (source == null) {
            _ghost.enabled = false;
            return;
        }

        _ghost.sprite = source.sprite;
        _ghost.flipX = source.flipX;
        _ghost.color = new Color(1f, 1f, 1f, ghostAlpha);
        var prefabRoot = config.prefab.transform;
        _ghost.transform.localPosition = prefabRoot.InverseTransformPoint(source.transform.position);
        _ghost.transform.localScale = source.transform.lossyScale;
        _ghostRoot.localScale = prefabRoot.localScale;
        _ghost.enabled = true;
    }

    private void SetGhostPosition(Vector2 ground) {
        _ghostRoot.position = ground.ToWorld();
    }

    private void CreateHighlight() {
        var go = new GameObject("DragCellHighlight");
        go.transform.SetParent(transform, false);
        _highlight = go.AddComponent<LineRenderer>();
        _highlight.useWorldSpace = true;
        _highlight.loop = true;
        _highlight.positionCount = 4;
        _highlight.startWidth = highlightLineWidth;
        _highlight.endWidth = highlightLineWidth;
        _highlight.numCapVertices = 0;
        _highlight.numCornerVertices = 2;
        // Рамка лежит на земле
        _highlight.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        _highlight.sortingOrder = highlightSortingOrder;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) _highlight.material = new Material(shader);
        _highlight.enabled = false;
    }

    private void ShowHighlight(GridCoord cell, bool valid) {
        var grid = Frame.Grid;
        var center = grid.CellCenter(cell);
        var h = grid.HalfSize * 0.95f;
        const float lift = 0.04f;
        _highlight.SetPosition(0, (center + new Vector2(-h, -h)).ToWorld(lift));
        _highlight.SetPosition(1, (center + new Vector2(-h, h)).ToWorld(lift));
        _highlight.SetPosition(2, (center + new Vector2(h, h)).ToWorld(lift));
        _highlight.SetPosition(3, (center + new Vector2(h, -h)).ToWorld(lift));
        var color = valid ? validColor : invalidColor;
        _highlight.startColor = color;
        _highlight.endColor = color;
        _highlight.enabled = true;
    }
}
