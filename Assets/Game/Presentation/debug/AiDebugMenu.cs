using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Дебаг-меню (F1): ручное управление ИИ (или игроком) через выпадающий список действий.
 * Действия отправляются в симуляцию обычными командами, поэтому подчиняются тем же правилам
 * (ресурсы, фаза закупки, свободные клетки и слоты).
 */
public sealed class AiDebugMenu : MonoBehaviour {
    [SerializeField] private bool visible = false;
    [SerializeField] private float referenceHeight = 600f;

    private enum DebugAction {
        AddResources,
        BuyUnit,
        BuyAndPlaceUnit,
        BuySlot,
        BuildTurret,
        DestroyTurret,
        UpgradeBase,
        SpecialWeapon,
        StartBattle,
        PlaceFromHand,
        TestScenario,
    }

    private static readonly string[] ActionNames = {
        "Добавить ресурсы",
        "Купить юнита (в руку)",
        "Купить и выставить юнита",
        "Купить слот турели",
        "Построить турель",
        "Уничтожить турель",
        "Улучшить базу",
        "Спец. оружие",
        "Начать бой",
        "Выставить всё из руки",
        "Тестовый сценарий",
    };

    private static readonly string[] TeamNames = { "ИИ (Right)", "Игрок (Left)" };
    private static readonly Team[] Teams = { Team.Right, Team.Left };

    private Simulation _simulation;
    private ConfigDatabase _db;

    private int _teamIndex;
    private int _actionIndex;
    private int _unitIndex;
    private int _turretIndex;
    private int _slotIndex;
    private int _scenarioIndex;
    private string _resourcesText = "100";
    private string _lastResult = "";

    // Открытый выпадающий список (одновременно может быть открыт только один)
    private string _openDropdown;
    private Vector2 _dropdownScroll;

    private Rect _windowRect = new Rect(10f, 60f, 300f, 10f);
    private readonly List<string> _optionsBuffer = new();

    // Область окна в экранных координатах (низ экрана = 0), чтобы клики по меню не уходили в поле
    private static Rect _screenRect;
    private static bool _shown;

    public static bool IsPointerOver(Vector2 screenPosition) {
        return _shown && _screenRect.Contains(screenPosition);
    }

    public void Initialize(Simulation simulation, ConfigDatabase db) {
        _simulation = simulation;
        _db = db;
    }

    private Team SelectedTeam => Teams[_teamIndex];
    private DebugAction SelectedAction => (DebugAction)_actionIndex;

    private void Update() {
#if UNITY_EDITOR
        // Сценарий, запрошенный автоматизацией (Temp/ClaudeAutomation: play <сценарий>)
        if (_simulation != null && Time.frameCount > 5) {
            var pending = UnityEditor.SessionState.GetString("ClaudeAutomation.PendingScenario", "");
            if (!string.IsNullOrEmpty(pending)) {
                UnityEditor.SessionState.EraseString("ClaudeAutomation.PendingScenario");
                _simulation.EnqueueCommand(new DebugScenarioCommand(_db, pending));
                visible = true;
                _actionIndex = (int)DebugAction.TestScenario;
                _scenarioIndex = System.Math.Max(0, System.Array.FindIndex(AbilityTestScenarios.All, sc => sc.Name == pending));
            }
        }
#endif
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) {
            visible = !visible;
        }
#endif
    }

    private void OnDisable() {
        _shown = false;
    }

    private void OnGUI() {
        _shown = visible && _simulation != null;
        if (!_shown) return;

        var scale = Mathf.Max(0.5f, Screen.height / referenceHeight);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        _windowRect.height = 10f; // пересчитывается GUILayout по содержимому
        _windowRect = GUILayout.Window((int)EntityId.ToULong(GetEntityId()), _windowRect, DrawWindow, "Debug: ИИ (F1)");
        _screenRect = new Rect(
            _windowRect.x * scale,
            Screen.height - (_windowRect.y + _windowRect.height) * scale,
            _windowRect.width * scale,
            _windowRect.height * scale);
    }

    private void DrawWindow(int id) {
        var fr = _simulation.Frame;
        fr.TryFindBaseByTeam(SelectedTeam, out var baseState);

        _simulation.AiAutoPlay = GUILayout.Toggle(_simulation.AiAutoPlay, "Автоигра ИИ");
        SimLog.Enabled = GUILayout.Toggle(SimLog.Enabled, "Лог симуляции (SimLog)");

        Dropdown("team", "Команда", TeamNames, ref _teamIndex);
        DrawInfo(fr, baseState);

        GUILayout.Space(4f);
        Dropdown("action", "Действие", ActionNames, ref _actionIndex);
        DrawParameters(baseState);

        GUILayout.Space(4f);
        GUI.enabled = baseState != null && _openDropdown == null;
        if (GUILayout.Button("Выполнить", GUILayout.Height(26f))) {
            _lastResult = Execute(baseState);
        }

        GUI.enabled = true;
        if (!string.IsNullOrEmpty(_lastResult)) {
            GUILayout.Label(_lastResult);
        }

        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }

    private void DrawInfo(Frame fr, BaseState baseState) {
        var phase = fr.IsBuyPhase ? "закупка" : $"бой ({Mathf.CeilToInt(fr.PhaseSecondsRemaining)} c)";
        GUILayout.Label($"Фаза: {phase}");
        if (baseState == null) {
            GUILayout.Label("База не найдена");
            return;
        }

        GUILayout.Label($"Ресурсы: {baseState.Resources}   Эпоха: {(baseState.Epoch != null ? baseState.Epoch.Name : "-")}");
        GUILayout.Label($"HP базы: {baseState.Health}/{baseState.MaxHealth}");
        if (SelectedTeam == AISystem.AiTeam) {
            GUILayout.Label($"ИИ: {AISystem.LastDecision}");
            if (!string.IsNullOrEmpty(AISystem.LastReserve)) GUILayout.Label($"Резерв: {AISystem.LastReserve}");
        }

        var units = 0;
        foreach (var pair in fr.Units) {
            if (pair.Value.IsAlive && pair.Value.Team == SelectedTeam) units++;
        }

        GUILayout.Label($"Юнитов на поле: {units}   В руке: {HandSummary(baseState)}");
    }

    private void DrawParameters(BaseState baseState) {
        switch (SelectedAction) {
            case DebugAction.BuyUnit:
            case DebugAction.BuyAndPlaceUnit:
                if (baseState == null) return;
                CollectOptions<UnitConfig>(baseState.Epoch, c => $"{c.name} ({c.cost})");
                if (_optionsBuffer.Count == 0) {
                    GUILayout.Label("Нет юнитов в этой эпохе");
                    return;
                }

                Dropdown("unit", "Юнит", _optionsBuffer.ToArray(), ref _unitIndex);
                break;

            case DebugAction.BuildTurret:
                if (baseState == null) return;
                CollectOptions<TurretConfig>(baseState.Epoch, c => $"{c.name} ({c.cost})");
                if (_optionsBuffer.Count == 0) {
                    GUILayout.Label("Нет турелей в этой эпохе");
                    return;
                }

                Dropdown("turret", "Турель", _optionsBuffer.ToArray(), ref _turretIndex);
                DrawSlotDropdown(baseState);
                break;

            case DebugAction.DestroyTurret:
                if (baseState == null) return;
                DrawSlotDropdown(baseState);
                break;

            case DebugAction.TestScenario: {
                var names = new string[AbilityTestScenarios.All.Length];
                for (var i = 0; i < names.Length; i++) names[i] = AbilityTestScenarios.All[i].Name;
                Dropdown("scenario", "Сценарий", names, ref _scenarioIndex);
                GUILayout.Label(AbilityTestScenarios.All[Mathf.Clamp(_scenarioIndex, 0, names.Length - 1)].Description);
                break;
            }

            case DebugAction.AddResources:
                GUILayout.BeginHorizontal();
                GUILayout.Label("Сколько", GUILayout.Width(70f));
                _resourcesText = GUILayout.TextField(_resourcesText);
                GUILayout.EndHorizontal();
                break;
        }
    }

    private void DrawSlotDropdown(BaseState baseState) {
        var slots = baseState.Slots ?? Array.Empty<Slot>();
        var names = new string[slots.Length];
        for (var i = 0; i < slots.Length; i++) {
            var slot = slots[i];
            var status = !slot.IsActive ? "закрыт" : slot.HasTurret ? "занят" : "свободен";
            names[i] = $"Слот {i + 1} — {status}";
        }

        if (names.Length == 0) {
            GUILayout.Label("У базы нет слотов");
            return;
        }

        Dropdown("slot", "Слот", names, ref _slotIndex);
    }

    private string Execute(BaseState baseState) {
        var team = SelectedTeam;
        switch (SelectedAction) {
            case DebugAction.BuyUnit: {
                var config = SelectedConfig<UnitConfig>(baseState.Epoch, _unitIndex);
                if (config == null) return "Юнит не выбран";
                _simulation.EnqueueCommand(new BuyUnitCommand(team, config));
                return $"Покупка: {config.name}";
            }
            case DebugAction.BuyAndPlaceUnit: {
                var config = SelectedConfig<UnitConfig>(baseState.Epoch, _unitIndex);
                if (config == null) return "Юнит не выбран";
                _simulation.EnqueueCommand(new BuyUnitCommand(team, config));
                _simulation.EnqueueCommand(new SpawnUnitCommand(team, config.id));
                return $"Покупка и выставление: {config.name}";
            }
            case DebugAction.PlaceFromHand: {
                var count = 0;
                foreach (var entry in baseState.Hand.Entries) {
                    for (var i = 0; i < entry.Count; i++) {
                        _simulation.EnqueueCommand(new SpawnUnitCommand(team, entry.UnitConfigId));
                        count++;
                    }
                }

                return count > 0 ? $"Выставление карточек: {count}" : "Рука пуста";
            }
            case DebugAction.BuildTurret: {
                var config = SelectedConfig<TurretConfig>(baseState.Epoch, _turretIndex);
                if (config == null) return "Турель не выбрана";
                _simulation.EnqueueCommand(new BuildTurretCommand(team, config.id, (TurretSlot)_slotIndex));
                return $"Постройка: {config.name} в слот {_slotIndex + 1}";
            }
            case DebugAction.DestroyTurret:
                _simulation.EnqueueCommand(new DestroyTurretCommand(team, (TurretSlot)_slotIndex));
                return $"Снос турели в слоте {_slotIndex + 1}";
            case DebugAction.BuySlot:
                _simulation.EnqueueCommand(new BuySlotCommand(team));
                return "Покупка слота";
            case DebugAction.UpgradeBase:
                _simulation.EnqueueCommand(new UpgradeBaseCommand(team));
                return "Улучшение базы";
            case DebugAction.SpecialWeapon:
                _simulation.EnqueueCommand(new SpecialWeaponCommand(team));
                return "Спец. оружие";
            case DebugAction.AddResources:
                if (!int.TryParse(_resourcesText, out var amount)) return "Неверное число";
                _simulation.EnqueueCommand(new DebugAddResourcesCommand(team, amount));
                return $"Ресурсы: {(amount >= 0 ? "+" : "")}{amount}";
            case DebugAction.StartBattle:
                _simulation.EnqueueCommand(new StartBattleCommand(team));
                return "Запуск боя";
            case DebugAction.TestScenario: {
                var scenario = AbilityTestScenarios.All[Mathf.Clamp(_scenarioIndex, 0, AbilityTestScenarios.All.Length - 1)];
                _simulation.EnqueueCommand(new DebugScenarioCommand(_db, scenario.Name));
                return $"Сценарий: {scenario.Name}";
            }
        }

        return "";
    }

    // ---------- Конфиги текущей эпохи ----------

    private void CollectOptions<T>(Epoch epoch, Func<T, string> label) where T : EntityConfig {
        _optionsBuffer.Clear();
        foreach (EntityType type in Enum.GetValues(typeof(EntityType))) {
            var config = _db.GetConfig<T>(epoch, type);
            if (config == null) continue;
            _optionsBuffer.Add(label(config));
        }
    }

    private T SelectedConfig<T>(Epoch epoch, int index) where T : EntityConfig {
        var configs = new List<T>();
        foreach (EntityType type in Enum.GetValues(typeof(EntityType))) {
            var config = _db.GetConfig<T>(epoch, type);
            if (config != null) configs.Add(config);
        }

        return index >= 0 && index < configs.Count ? configs[index] : default;
    }

    private string HandSummary(BaseState baseState) {
        var entries = baseState.Hand.Entries;
        if (entries.Count == 0) return "пусто";

        var sb = new StringBuilder();
        for (var i = 0; i < entries.Count; i++) {
            var config = _db.GetConfig<UnitConfig>(entries[i].UnitConfigId);
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(config != null ? config.name : "?").Append(" x").Append(entries[i].Count);
        }

        return sb.ToString();
    }

    // ---------- Выпадающий список на IMGUI ----------

    private void Dropdown(string key, string label, string[] options, ref int selected) {
        if (options.Length == 0) return;
        selected = Mathf.Clamp(selected, 0, options.Length - 1);

        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(70f));
        var isOpen = _openDropdown == key;
        if (GUILayout.Button((isOpen ? "▲ " : "▼ ") + options[selected])) {
            _openDropdown = isOpen ? null : key;
            _dropdownScroll = Vector2.zero;
        }

        GUILayout.EndHorizontal();

        if (_openDropdown != key) return;

        var height = Mathf.Min(options.Length * 24f, 200f);
        _dropdownScroll = GUILayout.BeginScrollView(_dropdownScroll, GUILayout.Height(height));
        for (var i = 0; i < options.Length; i++) {
            var style = i == selected ? GUI.skin.box : GUI.skin.button;
            if (GUILayout.Button(options[i], style)) {
                selected = i;
                _openDropdown = null;
            }
        }

        GUILayout.EndScrollView();
    }
}
