using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Перетаскивание юнитов в фазе закупки:
 *   - карточки из руки на клетку поля (начинается из HandCardView);
 *   - уже выставленных юнитов между клетками (ЛКМ / тач по клетке со своим юнитом);
 *   - выставленного юнита обратно в руку (отпустить над зоной "Вернуть в руку");
 *   - выделение лассо: протянуть ЛКМ по пустому месту поля — выделяются свои юниты внутри контура;
 *     перетаскивание любого выделенного юнита двигает всю группу (с сохранением расстановки),
 *     клик по пустому месту или Esc снимает выделение.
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
        // Группа выделенных юнитов
        Group,
    }

    [Header("Lasso")]
    [SerializeField] private Color lassoColor = new Color(1f, 1f, 1f, 0.85f);
    [SerializeField] private Color selectionColor = new Color(1f, 0.85f, 0.2f, 0.95f);
    [Tooltip("Сколько пикселей протянуть, чтобы начать лассо (меньше — это клик)")]
    [SerializeField] private float lassoStartPixels = 8f;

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

    // Выделение лассо
    private readonly HashSet<int> _selected = new();
    private readonly List<Vector2> _lassoPoints = new();
    private LineRenderer _lasso;
    private bool _pressPending;
    private bool _lassoActive;
    private Vector2 _pressPosition;
    private readonly List<LineRenderer> _selectionMarks = new();
    // Группа: якорный юнит (за него тянут) и пулы призраков/подсветок
    private GridCoord _anchorCell;
    private readonly List<int> _groupIds = new();
    private readonly List<GridCoord> _groupTargets = new();
    private readonly List<(Transform root, SpriteRenderer sprite)> _groupGhosts = new();
    private readonly List<LineRenderer> _groupHighlights = new();
    private bool _groupValid;

    public IReadOnlyCollection<int> Selected => _selected;
    public bool IsDragging => _source != DragSource.None;
    public bool IsCardDragging => _source == DragSource.Card;
    // Тащат юнитов с поля (одного или выделенную группу): показывается зона "Вернуть в руку"
    public bool IsFieldDragging => _source == DragSource.Field || _source == DragSource.Group;
    // Последняя позиция указателя при перетаскивании (для подсветки зоны возврата)
    public Vector2 PointerPosition { get; private set; }

    public void SetHandView(HandView hand) {
        _hand = hand;
    }

    private bool IsOverReturnZone(Vector2 screenPosition) {
        return (_source == DragSource.Field || _source == DragSource.Group) &&
               _hand != null && _hand.IsOverReturnZone(screenPosition);
    }

    private Frame Frame => _simulation.Frame;
    private Team LocalTeam => Frame.LocalPlayerTeam();

    public void Initialize(Simulation simulation, PlayerInputController input) {
        _simulation = simulation;
        _input = input;
        CreateGhost();
        _highlight = CreateHighlight("DragCellHighlight");
        _lasso = CreateLine("Lasso", lassoColor, highlightLineWidth * 0.8f, highlightSortingOrder + 1);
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

        if (_source == DragSource.Group) {
            UpdateGroupDrag(screenPosition);
            return;
        }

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

        if (_source == DragSource.Group) {
            EndGroupDrag(screenPosition);
            CancelDrag();
            return;
        }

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
        HideGroupVisuals();
    }

    // ---------- Юниты на поле ----------

    private void Update() {
        if (_simulation == null) return;

        if (!Frame.IsBuyPhase) {
            // Началась фаза боя — перетаскивание, лассо и выделение сбрасываются
            if (IsDragging) CancelDrag();
            CancelLasso();
            _selected.Clear();
            UpdateSelectionMarks();
            return;
        }

        PruneSelection();

#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) {
            _selected.Clear();
            CancelLasso();
        }

        var pointer = Pointer.current;
        if (pointer == null) {
            UpdateSelectionMarks();
            return;
        }

        var position = pointer.position.ReadValue();

        if (_source == DragSource.Field || _source == DragSource.Group) {
            if (pointer.press.wasReleasedThisFrame || !pointer.press.isPressed) {
                EndDrag(position);
            } else {
                UpdateDrag(position);
            }
        } else if (_pressPending || _lassoActive) {
            if (pointer.press.wasReleasedThisFrame || !pointer.press.isPressed) {
                EndLasso();
            } else {
                UpdateLasso(position);
            }
        } else if (pointer.press.wasPressedThisFrame && CanStartDrag &&
                   !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) &&
                   !AiDebugMenu.IsPointerOver(position)) {
            OnFieldPress(position);
        }
#endif
        UpdateSelectionMarks();
    }

    /** Нажатие на поле: свой юнит — перетаскивание (группы, если он выделен), иначе — начало лассо. */
    private void OnFieldPress(Vector2 screenPosition) {
        if (TryScreenToGround(screenPosition, out var ground) && Frame.Grid.TryWorldToCell(ground, out var cell) &&
            UnitDeployUtility.TryFindUnitAtCell(Frame, LocalTeam, cell, out var unit)) {
            if (_selected.Contains(unit.Id) && _selected.Count > 1) {
                BeginGroupDrag(unit, screenPosition);
            } else {
                _selected.Clear();
                TryBeginFieldDrag(screenPosition);
            }

            return;
        }

        _pressPending = true;
        _pressPosition = screenPosition;
        _lassoPoints.Clear();
    }

    // ---------- Лассо ----------

    private void UpdateLasso(Vector2 screenPosition) {
        if (!_lassoActive) {
            if ((screenPosition - _pressPosition).sqrMagnitude < lassoStartPixels * lassoStartPixels) return;
            _lassoActive = true;
            AddLassoPoint(_pressPosition);
        }

        AddLassoPoint(screenPosition);
        // Выделение обновляется прямо во время рисования контура
        SelectInsideLasso();
    }

    /** Выделить своих юнитов внутри текущего (замкнутого) контура лассо. */
    private void SelectInsideLasso() {
        _selected.Clear();
        if (_lassoPoints.Count < 3) return;
        foreach (var pair in Frame.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.Team != LocalTeam || unit.Temporary) continue;
            if (ContainsPoint(_lassoPoints, unit.Position.Flat)) _selected.Add(unit.Id);
        }
    }

    private void AddLassoPoint(Vector2 screenPosition) {
        if (!TryScreenToGround(screenPosition, out var ground)) return;
        if (_lassoPoints.Count > 0 && (_lassoPoints[^1] - ground).sqrMagnitude < 0.04f) return;
        _lassoPoints.Add(ground);
        _lasso.positionCount = _lassoPoints.Count;
        for (var i = 0; i < _lassoPoints.Count; i++) _lasso.SetPosition(i, _lassoPoints[i].ToWorld(0.06f));
        _lasso.enabled = _lassoPoints.Count > 1;
    }

    /** Отпустили: лассо выделяет своих юнитов внутри контура; короткий клик по пустому месту снимает выделение. */
    private void EndLasso() {
        if (_lassoActive) {
            SelectInsideLasso();
        } else {
            _selected.Clear();
        }

        CancelLasso();
    }

    private void CancelLasso() {
        _pressPending = false;
        _lassoActive = false;
        _lassoPoints.Clear();
        if (_lasso != null) _lasso.enabled = false;
    }

    /** Точка внутри многоугольника (чётность пересечений луча). */
    private static bool ContainsPoint(List<Vector2> polygon, Vector2 point) {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++) {
            var a = polygon[i];
            var b = polygon[j];
            if ((a.y > point.y) != (b.y > point.y) &&
                point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) {
                inside = !inside;
            }
        }

        return inside;
    }

    private void PruneSelection() {
        if (_selected.Count == 0) return;
        _selected.RemoveWhere(id => !Frame.Units.TryGetValue(id, out var unit) || !unit.IsAlive || unit.Team != LocalTeam);
    }

    /** Кольца под выделенными юнитами. */
    private void UpdateSelectionMarks() {
        var index = 0;
        if (Frame.IsBuyPhase) {
            foreach (var id in _selected) {
                if (!Frame.Units.TryGetValue(id, out var unit)) continue;
                if (index >= _selectionMarks.Count) _selectionMarks.Add(CreateRing());
                var ring = _selectionMarks[index++];
                var center = Frame.Grid.CellCenter(unit.HomeCell);
                var radius = Frame.Grid.HalfSize * 0.7f;
                for (var p = 0; p < ring.positionCount; p++) {
                    var angle = p * Mathf.PI * 2f / ring.positionCount;
                    ring.SetPosition(p, (center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius).ToWorld(0.05f));
                }

                ring.enabled = true;
            }
        }

        for (; index < _selectionMarks.Count; index++) _selectionMarks[index].enabled = false;
    }

    private LineRenderer CreateRing() {
        var ring = CreateLine("SelectionRing", selectionColor, highlightLineWidth, highlightSortingOrder + 2);
        ring.positionCount = 20;
        ring.loop = true;
        return ring;
    }

    // ---------- Перетаскивание группы ----------

    private void BeginGroupDrag(UnitState anchor, Vector2 screenPosition) {
        _source = DragSource.Group;
        _unitId = anchor.Id;
        _anchorCell = anchor.HomeCell;
        _groupIds.Clear();
        foreach (var id in _selected) _groupIds.Add(id);
        _groupIds.Sort();
        UpdateGroupDrag(screenPosition);
    }

    private void UpdateGroupDrag(Vector2 screenPosition) {
        HideGroupVisuals();
        _groupValid = false;
        if (IsOverReturnZone(screenPosition)) return;
        if (!TryScreenToGround(screenPosition, out var ground) || !Frame.Grid.TryWorldToCell(ground, out var cell)) return;

        var dc = cell.Column - _anchorCell.Column;
        var dr = cell.Row - _anchorCell.Row;
        _groupTargets.Clear();
        _groupValid = true;
        for (var i = 0; i < _groupIds.Count; i++) {
            if (!Frame.Units.TryGetValue(_groupIds[i], out var unit)) continue;
            var target = new GridCoord(unit.HomeCell.Column + dc, unit.HomeCell.Row + dr);
            _groupTargets.Add(target);
            var valid = IsGroupCellFree(target);
            _groupValid &= valid;

            var config = Frame.FindConfig<UnitConfig>(unit.ConfigId);
            var ghost = GroupGhost(i);
            ConfigureGhost(ghost.root, ghost.sprite, config);
            ghost.root.position = Frame.Grid.CellCenter(target).ToWorld();
            var highlight = GroupHighlight(i);
            SetHighlight(highlight, target, valid);
        }
    }

    /** Клетка свободна для группы: на своей половине и не занята юнитом вне группы. */
    private bool IsGroupCellFree(GridCoord cell) {
        if (!Frame.Grid.IsInTeamHalf(LocalTeam, cell)) return false;
        foreach (var pair in Frame.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.HomeCell != cell) continue;
            if (!_selected.Contains(unit.Id)) return false;
        }

        return true;
    }

    private void EndGroupDrag(Vector2 screenPosition) {
        if (!Frame.IsBuyPhase) return;
        if (IsOverReturnZone(screenPosition)) {
            // Раненых симуляция в руку не вернёт — они останутся на поле
            foreach (var id in _groupIds) _input.SendInput(new PlayerInput.ReturnUnit(id));
            _selected.Clear();
            return;
        }

        UpdateGroupDrag(screenPosition);
        if (!_groupValid || _groupTargets.Count != _groupIds.Count) return;
        _input.SendInput(new PlayerInput.MoveUnits(_groupIds.ToArray(), _groupTargets.ToArray()));
    }

    private (Transform root, SpriteRenderer sprite) GroupGhost(int index) {
        while (_groupGhosts.Count <= index) {
            var root = new GameObject("GroupGhost");
            root.transform.SetParent(transform, false);
            Billboard.Ensure(root);
            var spriteObject = new GameObject("Sprite");
            spriteObject.transform.SetParent(root.transform, false);
            var sprite = spriteObject.AddComponent<SpriteRenderer>();
            sprite.sortingOrder = ghostSortingOrder;
            _groupGhosts.Add((root.transform, sprite));
        }

        return _groupGhosts[index];
    }

    private LineRenderer GroupHighlight(int index) {
        while (_groupHighlights.Count <= index) _groupHighlights.Add(CreateHighlight("GroupCellHighlight"));
        return _groupHighlights[index];
    }

    private void HideGroupVisuals() {
        foreach (var ghost in _groupGhosts) ghost.sprite.enabled = false;
        foreach (var highlight in _groupHighlights) highlight.enabled = false;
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
        ConfigureGhost(_ghostRoot, _ghost, config);
    }

    private void ConfigureGhost(Transform root, SpriteRenderer ghost, UnitConfig config) {
        var source = config != null && config.prefab != null ? config.prefab.GetComponentInChildren<SpriteRenderer>() : null;
        if (source == null) {
            ghost.enabled = false;
            return;
        }

        ghost.sprite = source.sprite;
        ghost.flipX = source.flipX;
        ghost.color = new Color(1f, 1f, 1f, ghostAlpha);
        var prefabRoot = config.prefab.transform;
        ghost.transform.localPosition = prefabRoot.InverseTransformPoint(source.transform.position);
        ghost.transform.localScale = source.transform.lossyScale;
        root.localScale = prefabRoot.localScale;
        ghost.enabled = true;
    }

    private void SetGhostPosition(Vector2 ground) {
        _ghostRoot.position = ground.ToWorld();
    }

    private LineRenderer CreateHighlight(string lineName) {
        var line = CreateLine(lineName, validColor, highlightLineWidth, highlightSortingOrder);
        line.loop = true;
        line.positionCount = 4;
        return line;
    }

    /** Линия, лежащая на земле. */
    private LineRenderer CreateLine(string lineName, Color color, float width, int sortingOrder) {
        var go = new GameObject(lineName);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.startWidth = width;
        line.endWidth = width;
        line.numCapVertices = 0;
        line.numCornerVertices = 2;
        // Рамка лежит на земле
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        line.sortingOrder = sortingOrder;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) line.material = new Material(shader);
        line.startColor = color;
        line.endColor = color;
        line.enabled = false;
        return line;
    }

    private void ShowHighlight(GridCoord cell, bool valid) {
        SetHighlight(_highlight, cell, valid);
    }

    private void SetHighlight(LineRenderer highlight, GridCoord cell, bool valid) {
        var grid = Frame.Grid;
        var center = grid.CellCenter(cell);
        var h = grid.HalfSize * 0.95f;
        const float lift = 0.04f;
        highlight.SetPosition(0, (center + new Vector2(-h, -h)).ToWorld(lift));
        highlight.SetPosition(1, (center + new Vector2(-h, h)).ToWorld(lift));
        highlight.SetPosition(2, (center + new Vector2(h, h)).ToWorld(lift));
        highlight.SetPosition(3, (center + new Vector2(h, -h)).ToWorld(lift));
        var color = valid ? validColor : invalidColor;
        highlight.startColor = color;
        highlight.endColor = color;
        highlight.enabled = true;
    }
}
