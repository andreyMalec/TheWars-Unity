using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Сетка зданий на базах обеих команд и сами здания:
 *   - рамки клеток с отступами;
 *   - у каждого здания своё место: пустое место своей базы — полупрозрачная плашка "+ Название",
 *     построенное — плашка (или префаб) с подписью тира; у врага видны только построенные;
 *   - скрытые в текущей эпохе здания не рисуются;
 *   - бонусные здания появляются отдельно от сетки после заказа у архитектора.
 * Клик (ЛКМ / тап без сдвига) по своему зданию открывает его интерфейс (BuildingDialogView).
 */
public sealed class BaseBuildingsView : MonoBehaviour {
    [SerializeField] private float outlineWidth = 0.08f;
    [SerializeField] private Color outlineColor = new Color(1f, 1f, 1f, 0.25f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.9f, 0.3f, 1f);
    [SerializeField] private float emptyAlpha = 0.22f;
    [SerializeField] private float builtAlpha = 0.85f;
    [SerializeField] private float labelHeight = 1.2f;
    [SerializeField] private float clickMaxDistance = 12f;

    private sealed class BuildingVisual {
        public BuildingConfig Config;
        public GameObject Root;
        public MeshRenderer Plate;
        public LineRenderer Outline;
        public TextMeshPro Label;
        public GameObject Model;
        public string LabelText;
        public int Tier = int.MinValue;
        public bool Selected;
    }

    private sealed class BaseVisual {
        public int BaseId;
        public Team Team;
        public readonly List<BuildingVisual> Buildings = new();
    }

    private readonly List<BaseVisual> _bases = new();
    private Simulation _simulation;
    private BuildingDialogView _dialog;
    private Material _material;
    private Camera _camera;

    private bool _pressed;
    private Vector2 _pressPosition;

    private Frame Frame => _simulation.Frame;

    public void Initialize(Simulation simulation, BuildingDialogView dialog) {
        _simulation = simulation;
        _dialog = dialog;
        var shader = Shader.Find("Sprites/Default");
        _material = shader != null ? new Material(shader) : null;
    }

    private void LateUpdate() {
        if (_simulation == null) return;

        foreach (var pair in Frame.Bases) {
            var visual = GetOrCreate(pair.Value);
            Present(visual, pair.Value);
        }
    }

    // ---------- Клик по зданию ----------

    private void Update() {
        if (_simulation == null) return;
#if ENABLE_INPUT_SYSTEM
        var pointer = Pointer.current;
        if (pointer == null) return;
        var position = pointer.position.ReadValue();

        if (pointer.press.wasPressedThisFrame) {
            _pressed = !IsPointerOverUi(position);
            _pressPosition = position;
        }

        if (!_pressed || !pointer.press.wasReleasedThisFrame) return;
        _pressed = false;
        if ((position - _pressPosition).sqrMagnitude > clickMaxDistance * clickMaxDistance) return;
        if (IsPointerOverUi(position)) return;

        if (TryPickBuilding(position, out var building)) {
            _dialog.Open(building);
        }
#endif
    }

    private static bool IsPointerOverUi(Vector2 position) {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return true;
        return AiDebugMenu.IsPointerOver(position);
    }

    private bool TryPickBuilding(Vector2 screenPosition, out BuildingConfig building) {
        building = null;
        if (_camera == null) _camera = Camera.main;
        if (!WorldSpace.TryScreenToGround(_camera, screenPosition, out var ground)) return false;
        if (!Frame.TryFindBaseByTeam(Frame.LocalPlayerTeam(), out var baseState)) return false;

        var buildings = Frame.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var config = buildings[i];
            if (!IsShown(baseState, config, true)) continue;
            if (!Frame.Layout.Contains(baseState, config, ground)) continue;
            building = config;
            return true;
        }

        return false;
    }

    /** Своё здание видно и пустым (место для постройки), бонусное и вражеское — только построенным. */
    private bool IsShown(BaseState baseState, BuildingConfig config, bool own) {
        if (!BuildingUtility.IsVisible(Frame, baseState, config)) return false;
        var built = BuildingUtility.StateOf(baseState, config).IsBuilt;
        if (built) return true;
        return own && config.kind != BuildingKind.Bonus;
    }

    // ---------- Отрисовка ----------

    private BaseVisual GetOrCreate(BaseState baseState) {
        for (var i = 0; i < _bases.Count; i++) {
            if (_bases[i].BaseId == baseState.Id) return _bases[i];
        }

        var visual = new BaseVisual { BaseId = baseState.Id, Team = baseState.Team };
        var root = new GameObject($"BaseBuildings {baseState.Team}");
        root.transform.SetParent(transform, false);

        var layout = Frame.Layout;
        var half = layout.CellSize * 0.5f;
        for (var column = 0; column < layout.Columns; column++) {
            for (var row = 0; row < layout.Rows; row++) {
                var center = layout.CellCenter(baseState, new Vector2Int(column, row));
                CreateOutline(root.transform, "Cell", center, half, outlineColor, -95);
            }
        }

        var buildings = layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            visual.Buildings.Add(CreateBuilding(root.transform, baseState, buildings[i]));
        }

        _bases.Add(visual);
        return visual;
    }

    private BuildingVisual CreateBuilding(Transform parent, BaseState baseState, BuildingConfig config) {
        var layout = Frame.Layout;
        var center = layout.BuildingCenter(baseState, config);
        var size = layout.CellSize;

        var root = new GameObject(config.Name);
        root.transform.SetParent(parent, false);
        root.transform.position = center.ToWorld();

        var plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plate.name = "Plate";
        var collider = plate.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        plate.transform.SetParent(root.transform, false);
        plate.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        plate.transform.localScale = new Vector3(size * 0.92f, size * 0.92f, 1f);
        var plateRenderer = plate.GetComponent<MeshRenderer>();
        if (_material != null) plateRenderer.material = new Material(_material);
        plateRenderer.sortingOrder = -90;

        var outline = CreateOutline(root.transform, "Outline", center, size * 0.5f, selectedColor, -85);
        outline.enabled = false;

        var labelObject = new GameObject("Label");
        labelObject.transform.SetParent(root.transform, false);
        labelObject.transform.localPosition = new Vector3(0f, labelHeight, 0f);
        Billboard.Ensure(labelObject);
        var label = labelObject.AddComponent<TextMeshPro>();
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.enableAutoSizing = true;
        label.fontSizeMin = 2f;
        label.fontSizeMax = 7f;
        label.rectTransform.sizeDelta = new Vector2(size * 1.3f, size * 0.7f);
        label.color = Color.white;
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(0, 0, 0, 200);
        label.sortingOrder = 500;

        return new BuildingVisual {
            Config = config,
            Root = root,
            Plate = plateRenderer,
            Outline = outline,
            Label = label,
        };
    }

    private void Present(BaseVisual visual, BaseState baseState) {
        var own = baseState.Team == Frame.LocalPlayerTeam();
        for (var i = 0; i < visual.Buildings.Count; i++) {
            var building = visual.Buildings[i];
            var config = building.Config;
            var shown = IsShown(baseState, config, own);
            if (building.Root.activeSelf != shown) building.Root.SetActive(shown);
            if (!shown) continue;

            var state = BuildingUtility.StateOf(baseState, config);
            var tier = state.IsBuilt ? state.DisplayTier(config) : -1;
            if (tier != building.Tier) {
                building.Tier = tier;
                ApplyLook(building, state);
            }

            var selected = own && _dialog != null && _dialog.Current == config;
            if (selected != building.Selected) {
                building.Selected = selected;
                building.Outline.enabled = selected;
            }
        }
    }

    private void ApplyLook(BuildingVisual building, BuildingState state) {
        var config = building.Config;
        var color = config.color;
        color.a = state.IsBuilt ? builtAlpha : emptyAlpha;
        if (building.Plate.sharedMaterial != null) building.Plate.sharedMaterial.color = color;

        var text = state.IsBuilt
            ? $"{config.Name}\n<b>{BuildingConfig.TierName(state.DisplayTier(config))}</b>"
            : $"+ {config.Name}";
        if (building.LabelText != text) {
            building.LabelText = text;
            building.Label.text = text;
        }

        building.Label.alpha = state.IsBuilt ? 1f : 0.6f;

        if (state.IsBuilt && config.prefab != null && building.Model == null) {
            building.Model = Instantiate(config.prefab, building.Root.transform);
            building.Model.transform.localPosition = Vector3.zero;
        } else if (!state.IsBuilt && building.Model != null) {
            Destroy(building.Model);
            building.Model = null;
        }
    }

    private LineRenderer CreateOutline(Transform parent, string objectName, Vector2 center, float half, Color color,
        int order) {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = 4;
        const float lift = 0.03f;
        line.SetPosition(0, (center + new Vector2(-half, -half)).ToWorld(lift));
        line.SetPosition(1, (center + new Vector2(-half, half)).ToWorld(lift));
        line.SetPosition(2, (center + new Vector2(half, half)).ToWorld(lift));
        line.SetPosition(3, (center + new Vector2(half, -half)).ToWorld(lift));
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        line.startWidth = outlineWidth;
        line.endWidth = outlineWidth;
        line.numCapVertices = 0;
        line.numCornerVertices = 2;
        line.startColor = color;
        line.endColor = color;
        if (_material != null) line.material = _material;
        line.sortingOrder = order;
        return line;
    }
}
