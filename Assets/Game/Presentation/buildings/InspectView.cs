using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * ПКМ по юниту или своему зданию в фазе закупки — карточка с итоговыми бонусами в виде модификаторов:
 * для юнита — база → итог по каждому стату и откуда взялась разница (каждое здание со своим бонусом),
 * для здания — вклад каждого тира и специализации и суммарный бонус.
 * Закрывается кликом, Esc или с началом боя. Удержание ПКМ с движением — по-прежнему панорама камеры.
 */
public sealed class InspectView : MonoBehaviour {
    [SerializeField] private Vector2 referenceResolution = new Vector2(800f, 600f);
    [SerializeField] private int canvasSortingOrder = 30;
    [SerializeField] private float clickMaxPixels = 6f;

    private Simulation _simulation;
    private BaseBuildingsView _buildings;
    private Camera _camera;
    private RectTransform _canvasRect;
    private RectTransform _panel;
    private TextMeshProUGUI _text;
    private Vector2 _rightPress;
    private bool _rightPressed;
    private readonly List<(BuildingConfig building, BuildingBonus bonus)> _sources = new();

    private Frame Frame => _simulation.Frame;

    public void Initialize(Simulation simulation, BaseBuildingsView buildings) {
        _simulation = simulation;
        _buildings = buildings;
        var canvas = UiKit.OverlayCanvas("InspectCanvas", transform, canvasSortingOrder, referenceResolution);
        _canvasRect = (RectTransform)canvas.transform;

        var column = UiKit.Column(canvas.transform, 2f, 8, UiKit.PanelColor);
        _panel = (RectTransform)column.transform;
        _panel.pivot = new Vector2(0f, 1f);
        _panel.anchorMin = _panel.anchorMax = Vector2.zero;
        var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _text = UiKit.Text(column.transform, "", 11f, FontStyles.Normal, null, false);
        _text.textWrappingMode = TextWrappingModes.NoWrap;
        // Панель не перехватывает клики
        column.GetComponent<Image>().raycastTarget = false;
        _panel.gameObject.SetActive(false);
    }

    private void Update() {
        if (_simulation == null) return;
        if (!Frame.IsBuyPhase) {
            Hide();
            return;
        }

#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;
        var position = mouse.position.ReadValue();
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Hide();
        if (mouse.leftButton.wasPressedThisFrame) Hide();

        if (mouse.rightButton.wasPressedThisFrame) {
            _rightPress = position;
            _rightPressed = true;
        }

        if (!_rightPressed || !mouse.rightButton.wasReleasedThisFrame) return;
        _rightPressed = false;
        // Протянули — это была панорама камеры
        if ((position - _rightPress).sqrMagnitude > clickMaxPixels * clickMaxPixels) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        var text = Describe(position);
        if (string.IsNullOrEmpty(text)) {
            Hide();
            return;
        }

        Show(text, position);
#endif
    }

    private void Hide() {
        if (_panel != null && _panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
    }

    private void Show(string text, Vector2 screenPosition) {
        _text.text = text;
        _panel.gameObject.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPosition, null, out var local);
        // Локальные координаты от центра канваса -> от левого нижнего угла; не выходим за экран
        var size = _canvasRect.rect.size;
        var point = local + size * 0.5f + new Vector2(12f, -12f);
        var panelSize = _panel.rect.size;
        point.x = Mathf.Clamp(point.x, 0f, Mathf.Max(0f, size.x - panelSize.x));
        point.y = Mathf.Clamp(point.y, Mathf.Min(size.y, panelSize.y), size.y);
        _panel.anchoredPosition = point;
    }

    private string Describe(Vector2 screenPosition) {
        if (_camera == null) _camera = Camera.main;
        if (WorldSpace.TryScreenToGround(_camera, screenPosition, out var ground) &&
            Frame.Grid.TryWorldToCell(ground, out var cell)) {
            foreach (var pair in Frame.Units) {
                var unit = pair.Value;
                if (unit.IsAlive && unit.HomeCell == cell) return DescribeUnit(unit);
            }
        }

        return _buildings != null && _buildings.TryPickBuilding(screenPosition, out var building)
            ? DescribeBuilding(building)
            : null;
    }

    // ---------- Юнит ----------

    private string DescribeUnit(UnitState unit) {
        var config = Frame.FindConfig<UnitConfig>(unit.ConfigId);
        if (config == null) return null;
        var sb = new StringBuilder();
        var own = unit.Team == Frame.LocalPlayerTeam();
        sb.AppendLine($"<b>{config.Name}</b> <color=#{(own ? "8fd18f" : "ff8a80")}>{(own ? "свой" : "враг")}</color>" +
                      (config.epoch != null ? $"  <size=9>{config.epoch.Name}</size>" : ""));

        var health = unit.Health < unit.MaxHealth ? $"{unit.Health}/{unit.MaxHealth}" : $"{unit.MaxHealth}";
        Stat(sb, "Здоровье", config.maxHealth, unit.MaxHealth, "0", health);
        Stat(sb, "Урон", config.damage, unit.Stats.Get(StatType.Damage), "0.#");
        Stat(sb, "Скорость атаки", 1f, unit.Stats.Get(StatType.AttackSpeed), "x0.##");
        Stat(sb, "Скорость", config.speed, unit.Stats.Get(StatType.MoveSpeed), "0.#");
        Stat(sb, "Шанс крита", config.critChance * 100f, unit.Stats.Get(StatType.CritChance) * 100f, "0'%'");

        if (Frame.TryFindBaseByTeam(unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team, out var baseState)) {
            BuildingUtility.UnitBonusSources(Frame, baseState, config.entityType, _sources);
            sb.AppendLine();
            sb.AppendLine("<b>Модификаторы</b>");
            if (_sources.Count == 0) sb.AppendLine("<color=#bfbfcc>нет</color>");
            foreach (var (building, bonus) in _sources) {
                var state = BuildingUtility.StateOf(baseState, building);
                var tier = BuildingConfig.TierName(state.Tier);
                var spec = state.IsSpecialized && state.Specialization < building.specializations.Length
                    ? $" · {building.specializations[state.Specialization].name}"
                    : "";
                sb.AppendLine($"<color=#8fd18f>{bonus.Describe()}</color>  <size=9><color=#bfbfcc>{building.Name} {tier}{spec}</color></size>");
            }
        }

        if (own) {
            sb.AppendLine();
            sb.Append($"Содержание: {ResourceIcons.Format(ResourceType.Food, UpkeepUtility.Of(_simulation.World, config))}/бой");
        }

        return sb.ToString().TrimEnd();
    }

    /** Строка стата: "Урон 25 → 30 (+20%)"; без изменений — просто значение. */
    private static void Stat(StringBuilder sb, string label, float baseValue, float value, string format, string shown = null) {
        var text = shown ?? value.ToString(format);
        if (Mathf.Approximately(baseValue, value)) {
            sb.AppendLine($"{label}: {text}");
            return;
        }

        var delta = baseValue != 0f ? (value - baseValue) / baseValue : 0f;
        var color = value > baseValue ? "8fd18f" : "ff8a80";
        var percent = baseValue != 0f ? $" ({(delta > 0 ? "+" : "")}{Mathf.RoundToInt(delta * 100f)}%)" : "";
        sb.AppendLine($"{label}: <color=#bfbfcc>{baseValue.ToString(format)}</color> → <color=#{color}>{text}</color>{percent}");
    }

    // ---------- Здание ----------

    private string DescribeBuilding(BuildingConfig building) {
        if (!Frame.TryFindBaseByTeam(Frame.LocalPlayerTeam(), out var baseState)) return null;
        var state = BuildingUtility.StateOf(baseState, building);
        var sb = new StringBuilder();
        sb.AppendLine($"<b>{building.Name}</b>  {(state.IsBuilt ? BuildingConfig.TierName(state.Tier) : "<color=#bfbfcc>не построено</color>")}");
        var income = building.kind is BuildingKind.Economy or BuildingKind.Bonus ? ResourceIcons.Tag(building.resource) : null;

        var target = building.kind switch {
            BuildingKind.Units => "юнитам своего типа",
            BuildingKind.Bonus => "всем юнитам и башням",
            BuildingKind.Towers => "всем башням",
            BuildingKind.Economy => "доход",
            BuildingKind.Infirmary => "лечение",
            _ => null,
        };
        if (target != null) sb.AppendLine($"<size=9><color=#bfbfcc>действует: {target}</color></size>");

        if (!state.IsBuilt || building.tiers == null) return sb.ToString().TrimEnd();

        sb.AppendLine();
        sb.AppendLine("<b>Модификаторы</b>");
        var last = Mathf.Min(state.Tier, building.tiers.Length - 1);
        var any = false;
        for (var t = 0; t <= last; t++) {
            var bonus = building.tiers[t].bonus;
            if (bonus.IsEmpty) continue;
            any = true;
            sb.AppendLine($"<color=#8fd18f>{bonus.Describe(income)}</color>  <size=9><color=#bfbfcc>{BuildingConfig.TierName(t)}</color></size>");
        }

        if (state.IsSpecialized && building.specializations != null && state.Specialization < building.specializations.Length) {
            var spec = building.specializations[state.Specialization];
            any = true;
            sb.AppendLine($"<color=#8fd18f>{spec.bonus.Describe(income)}</color>  <size=9><color=#bfbfcc>специализация {spec.name}</color></size>");
        }

        if (!any) sb.AppendLine("<color=#bfbfcc>нет</color>");
        var total = BuildingUtility.TotalBonus(building, state);
        if (!total.IsEmpty) {
            sb.AppendLine();
            sb.Append($"<b>Итого:</b> {total.Describe(income)}");
        }

        return sb.ToString().TrimEnd();
    }
}
