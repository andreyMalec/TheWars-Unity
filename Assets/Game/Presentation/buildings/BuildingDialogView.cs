using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Внутренний интерфейс здания (диалог справа): тир и улучшения, специализация,
 * плюс раздел по типу здания — найм юнитов, турели и слоты, доход, заказ бонусных зданий.
 * Всё строится кодом. Содержимое пересобирается при изменении зданий/слотов/фазы,
 * а цены, доступность кнопок и счётчики обновляются каждый кадр.
 * Действия уходят в симуляцию обычными командами через PlayerInputController.
 */
public sealed class BuildingDialogView : MonoBehaviour {
    [SerializeField] private float panelWidth = 300f;
    [Tooltip("Отступы панели от верха и низа экрана (сверху — ресурсы, снизу — рука)")]
    [SerializeField] private float topMargin = 76f;
    [SerializeField] private float bottomMargin = 70f;
    [SerializeField] private Vector2 referenceResolution = new Vector2(800f, 600f);
    [SerializeField] private int canvasSortingOrder = 20;

    private Simulation _simulation;
    private PlayerInputController _input;

    private RectTransform _panel;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _subtitle;
    private RectTransform _content;
    private ScrollRect _scroll;

    private BuildingConfig _building;
    private int _signature;
    private int _hireCount = 1;
    private readonly List<Action> _updaters = new();

    public BuildingConfig Current => _building;
    public bool IsOpen => _building != null;

    private Frame Frame => _simulation.Frame;
    private Team Team => Frame.LocalPlayerTeam();

    public void Initialize(Simulation simulation, PlayerInputController input) {
        _simulation = simulation;
        _input = input;
        Build();
        Close();
    }

    public void Open(BuildingConfig building) {
        if (_building != building) _hireCount = 1;
        _building = building;
        _panel.gameObject.SetActive(true);
        _signature = int.MinValue;
        _scroll.verticalNormalizedPosition = 1f;
    }

    public void Close() {
        _building = null;
        _updaters.Clear();
        if (_panel != null) _panel.gameObject.SetActive(false);
    }

    private void Update() {
        if (_building == null || _simulation == null) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) {
            Close();
            return;
        }
#endif

        if (!Frame.TryFindBaseByTeam(Team, out var baseState)) return;
        if (!BuildingUtility.IsVisible(Frame, baseState, _building)) {
            // Здание скрылось (смена эпохи)
            Close();
            return;
        }

        var signature = Signature(baseState);
        var rebuilt = signature != _signature;
        if (rebuilt) {
            _signature = signature;
            Rebuild(baseState);
        }

        for (var i = 0; i < _updaters.Count; i++) {
            _updaters[i]();
        }

        // Раскладка в этом же кадре, иначе новое содержимое мелькает неразложенным
        if (rebuilt) LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
    }

    private int Signature(BaseState baseState) {
        var hash = baseState.BuildingsVersion;
        hash = hash * 31 + BuildingUtility.EpochIndex(Frame, baseState.Epoch);
        hash = hash * 31 + (int)Frame.Phase;
        if (baseState.Slots != null) {
            foreach (var slot in baseState.Slots) {
                hash = hash * 31 + (slot.IsActive ? 1 : 0) + (slot.HasTurret ? 2 : 0);
                hash = hash * 31 + slot.TurretConfigId.GetHashCode();
            }
        }

        return hash;
    }

    // ---------- Каркас ----------

    private void Build() {
        var canvas = UiKit.OverlayCanvas("BuildingDialogCanvas", transform, canvasSortingOrder, referenceResolution);

        _panel = UiKit.Rect("BuildingDialog", canvas.transform);
        // Растягивается по высоте экрана между верхней панелью и рукой
        _panel.anchorMin = new Vector2(1f, 0f);
        _panel.anchorMax = new Vector2(1f, 1f);
        _panel.pivot = new Vector2(1f, 0.5f);
        _panel.offsetMin = new Vector2(-10f - panelWidth, bottomMargin);
        _panel.offsetMax = new Vector2(-10f, -topMargin);
        _panel.gameObject.AddComponent<Image>().color = UiKit.PanelColor;

        // Заголовок
        var header = UiKit.Rect("Header", _panel);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, 46f);
        header.anchoredPosition = Vector2.zero;

        _title = UiKit.Text(header, "", 17f, FontStyles.Bold, null, false);
        _title.rectTransform.anchorMin = new Vector2(0f, 0.45f);
        _title.rectTransform.anchorMax = new Vector2(1f, 1f);
        _title.rectTransform.offsetMin = new Vector2(10f, 0f);
        _title.rectTransform.offsetMax = new Vector2(-40f, -4f);
        _title.alignment = TextAlignmentOptions.BottomLeft;

        _subtitle = UiKit.Text(header, "", 12f, FontStyles.Normal, UiKit.MutedText, false);
        _subtitle.rectTransform.anchorMin = new Vector2(0f, 0f);
        _subtitle.rectTransform.anchorMax = new Vector2(1f, 0.45f);
        _subtitle.rectTransform.offsetMin = new Vector2(10f, 0f);
        _subtitle.rectTransform.offsetMax = new Vector2(-40f, 0f);
        _subtitle.alignment = TextAlignmentOptions.TopLeft;

        var close = UiKit.Button(header, "X", Close, UiKit.DangerButtonColor);
        var closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.sizeDelta = new Vector2(26f, 26f);
        closeRect.anchoredPosition = new Vector2(-8f, -8f);

        // Прокручиваемое содержимое
        var viewport = UiKit.Rect("Viewport", _panel);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(8f, 8f);
        viewport.offsetMax = new Vector2(-8f, -50f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var viewportHit = viewport.gameObject.AddComponent<Image>();
        viewportHit.color = new Color(0f, 0f, 0f, 0f);

        var column = UiKit.Column(viewport, 6f);
        _content = (RectTransform)column.transform;
        _content.anchorMin = new Vector2(0f, 1f);
        _content.anchorMax = new Vector2(1f, 1f);
        _content.pivot = new Vector2(0.5f, 1f);
        _content.sizeDelta = Vector2.zero;
        var fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _scroll = viewport.gameObject.AddComponent<ScrollRect>();
        _scroll.content = _content;
        _scroll.viewport = viewport;
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 20f;
        _scroll.inertia = false;
    }

    // ---------- Содержимое ----------

    private void Rebuild(BaseState baseState) {
        _updaters.Clear();
        UiKit.Clear(_content);

        var config = _building;
        var state = BuildingUtility.StateOf(baseState, config);
        _title.text = config.Name;
        _subtitle.text = state.IsBuilt
            ? $"{BuildingConfig.TierName(state.DisplayTier(config))}{SpecializationSuffix(config, state)}"
            : config.kind == BuildingKind.Bonus ? "Не заказано" : "Место пустое";

        if (!string.IsNullOrEmpty(config.description)) {
            UiKit.Text(_content, config.description, 12f, FontStyles.Italic, UiKit.MutedText);
        }

        if (!Frame.IsBuyPhase) {
            UiKit.Text(_content, "Идёт бой: действия доступны только в фазе закупки.", 12f, FontStyles.Normal,
                UiKit.WarnText);
        }

        BuildTierSection(baseState, config, state);

        if (!state.IsBuilt) return;

        switch (config.kind) {
            case BuildingKind.Units:
                BuildUnitsSection(baseState, config, state);
                break;
            case BuildingKind.Towers:
                BuildTowersSection(baseState);
                break;
            case BuildingKind.Economy:
                BuildEconomySection(baseState, config);
                break;
            case BuildingKind.Architect:
                BuildArchitectSection(baseState);
                break;
            case BuildingKind.Infirmary:
                BuildInfirmarySection(baseState);
                break;
        }
    }

    private static string SpecializationSuffix(BuildingConfig config, BuildingState state) {
        return state.IsSpecialized && state.Specialization < config.specializations.Length
            ? $" · {config.specializations[state.Specialization].name}"
            : "";
    }

    private Transform Section(string title) {
        var column = UiKit.Column(_content, 4f, 6, UiKit.SectionColor);
        if (!string.IsNullOrEmpty(title)) UiKit.Text(column.transform, title, 13f, FontStyles.Bold);
        return column.transform;
    }

    // ---------- Тиры и специализация ----------

    private void BuildTierSection(BaseState baseState, BuildingConfig config, BuildingState state) {
        var section = Section(state.IsBuilt ? "Улучшения" : "Постройка");

        if (state.IsBuilt) {
            var current = BuildingUtility.TotalBonus(config, state);
            UiKit.Text(section, $"Сейчас: {current.Describe(Income(config))}", 12f, FontStyles.Normal, UiKit.GoodText);
        }

        if (config.tiers == null || config.tiers.Length == 0) {
            UiKit.Text(section, "У здания нет тиров.", 12f, FontStyles.Normal, UiKit.MutedText);
            return;
        }

        var next = state.Tier + 1;
        if (next < config.tiers.Length) {
            var tier = config.tiers[next];
            var price = ResourceUtility.PriceOf(tier);
            var label = next == 0
                ? config.kind == BuildingKind.Bonus ? "Заказать" : "Построить"
                : $"Улучшить до {BuildingConfig.TierName(next)}";
            if (!tier.bonus.IsEmpty) {
                UiKit.Text(section, $"{BuildingConfig.TierName(next)}: {tier.bonus.Describe(Income(config))}", 12f);
            }

            var newUnit = BuildingUtility.UnitUnlockedByTier(Frame, baseState, config, next);
            if (newUnit != null) {
                UiKit.Text(section, $"Открывает найм: <b>{newUnit.Name}</b>", 12f, FontStyles.Normal, UiKit.GoodText);
            }

            UiKit.Text(section, $"Цена: {ResourceIcons.Format(price)}", 12f, FontStyles.Normal, UiKit.MutedText);
            var requirement = UiKit.Text(section, "", 11f, FontStyles.Normal, UiKit.WarnText);
            var button = UiKit.Button(section, label,
                () => _input.SendInput(new PlayerInput.UpgradeBuilding(config.id)), UiKit.AccentButtonColor, -1f, 28f);

            _updaters.Add(() => {
                var reason = TierBlockReason(baseState, config, next, tier.requiredEpoch, price);
                SetText(requirement, reason);
                button.interactable = reason.Length == 0;
            });
        } else {
            UiKit.Text(section, "Максимальный уровень.", 12f, FontStyles.Normal, UiKit.MutedText);
        }

        if (state.IsBuilt) BuildSpecializationSection(baseState, config, state);
    }

    private void BuildSpecializationSection(BaseState baseState, BuildingConfig config, BuildingState state) {
        if (!config.HasSpecializations) return;
        var section = Section("Специализация");

        if (state.IsSpecialized) {
            var chosen = config.specializations[state.Specialization];
            UiKit.Text(section, $"Выбрана: <b>{chosen.name}</b> — {chosen.bonus.Describe(Income(config))}", 12f, FontStyles.Normal,
                UiKit.GoodText);
            UiKit.Text(section, "При смене эпохи сбросится, и можно будет выбрать заново.", 11f, FontStyles.Italic,
                UiKit.MutedText);
            return;
        }

        if (state.Tier < config.specializationMinTier) {
            UiKit.Text(section, $"Откроется на {BuildingConfig.TierName(config.specializationMinTier)}.", 12f,
                FontStyles.Normal, UiKit.MutedText);
            return;
        }

        if (!config.HasSpecializationsFor(baseState.Epoch)) {
            UiKit.Text(section, "В этой эпохе нет специализаций.", 12f, FontStyles.Normal, UiKit.MutedText);
            return;
        }

        UiKit.Text(section, "Выбор одной специализации до смены эпохи:", 12f);
        for (var i = 0; i < config.specializations.Length; i++) {
            if (!config.IsSpecializationAvailable(i, baseState.Epoch)) continue;
            var index = i;
            var spec = config.specializations[i];
            var price = ResourceUtility.PriceOf(spec);
            var card = UiKit.Column(section, 3f, 5, new Color(1f, 1f, 1f, 0.05f)).transform;
            UiKit.Text(card, spec.name, 13f, FontStyles.Bold);
            if (!string.IsNullOrEmpty(spec.description)) {
                UiKit.Text(card, spec.description, 11f, FontStyles.Italic, UiKit.MutedText);
            }

            UiKit.Text(card, spec.bonus.Describe(Income(config)), 12f, FontStyles.Normal, UiKit.GoodText);
            UiKit.Text(card, $"Цена: {ResourceIcons.Format(price)}", 11f, FontStyles.Normal, UiKit.MutedText);
            var requirement = UiKit.Text(card, "", 11f, FontStyles.Normal, UiKit.WarnText);
            var button = UiKit.Button(card, "Выбрать",
                () => _input.SendInput(new PlayerInput.SpecializeBuilding(config.id, index)));
            _updaters.Add(() => {
                var reason = CommonBlockReason(baseState, null, price);
                SetText(requirement, reason);
                button.interactable = reason.Length == 0;
            });
        }
    }

    private string TierBlockReason(BaseState baseState, BuildingConfig config, int tier, Epoch requiredEpoch,
        in Price price) {
        if (tier == 0 && config.kind == BuildingKind.Bonus &&
            !BuildingUtility.CanOrderBonus(Frame, baseState, config)) {
            return $"Нужен архитектор уровня {BuildingConfig.TierName(config.requiredArchitectTier)}";
        }

        return CommonBlockReason(baseState, requiredEpoch, price);
    }

    private string CommonBlockReason(BaseState baseState, Epoch requiredEpoch, in Price price) {
        if (!Frame.IsBuyPhase) return "Только в фазе закупки";
        if (!BuildingUtility.IsEpochReached(Frame, baseState, requiredEpoch)) {
            return $"Нужна эпоха: {EpochName(requiredEpoch)}";
        }

        var missing = ResourceIcons.Missing(baseState.Bank, price);
        return missing.Length > 0 ? $"Не хватает: {missing}" : "";
    }

    /** Подпись дохода в бонусах: иконка ресурса здания. */
    private static string Income(BuildingConfig config) => ResourceIcons.Tag(config.resource);

    private static string EpochName(Epoch epoch) {
        return epoch != null ? epoch.Name : "";
    }

    // ---------- Казарма ----------

    private void BuildUnitsSection(BaseState baseState, BuildingConfig config, BuildingState state) {
        var section = Section("Найм");
        var unit = BuildingUtility.HiredUnit(Frame, baseState, config);
        if (unit == null) {
            UiKit.Text(section, "В текущей эпохе нет юнитов этого типа.", 12f, FontStyles.Normal, UiKit.MutedText);
            return;
        }

        // Юнит текущей эпохи ещё не открыт: подсказка, какой тир его даст
        if (config.tiers != null) {
            for (var t = state.Tier + 1; t < config.tiers.Length; t++) {
                var locked = BuildingUtility.UnitUnlockedByTier(Frame, baseState, config, t);
                if (locked == null) continue;
                if (BuildingUtility.IsEpochReached(Frame, baseState, config.tiers[t].requiredEpoch)) {
                    UiKit.Text(section, $"<b>{locked.Name}</b> откроется на {BuildingConfig.TierName(t)}", 12f,
                        FontStyles.Normal, UiKit.WarnText);
                }

                break;
            }
        }

        var info = UiKit.Row(section, 8f);
        UiKit.Icon(info.transform, UiKit.SpriteOf(unit.prefab), 52f);
        var stats = UiKit.Text(info.transform, "", 12f);
        if (!string.IsNullOrEmpty(unit.description)) {
            UiKit.Text(section, unit.description, 11f, FontStyles.Italic, UiKit.MutedText);
        }

        var countLabel = UiKit.Text(section, "", 12f);
        var slider = UiKit.Slider(section);
        slider.minValue = 1;
        slider.onValueChanged.AddListener(v => _hireCount = Mathf.RoundToInt(v));

        var quick = UiKit.Row(section, 4f);
        UiKit.Button(quick.transform, "x2", () => SetHireCount(2, unit, baseState));
        UiKit.Button(quick.transform, "x5", () => SetHireCount(5, unit, baseState));
        UiKit.Button(quick.transform, "На все", () => SetHireCount(int.MaxValue, unit, baseState));

        var hire = UiKit.Button(section, "", () => {
            var affordable = Affordable(unit, baseState);
            var count = Mathf.Clamp(_hireCount, 1, Mathf.Max(1, affordable));
            _input.SendInput(new PlayerInput.HireUnits(unit.id, count));
        }, UiKit.AccentButtonColor, -1f, 30f);

        UiKit.Text(section, "Нанятые юниты попадают в руку — перетащите их на поле.", 11f, FontStyles.Italic,
            UiKit.MutedText);

        var rebuy = UiKit.Toggle(section, "Докупать погибших (сразу встают на поле)", state.AutoRebuy,
            on => _input.SendInput(new PlayerInput.SetAutoRebuy(config.id, on)));
        _updaters.Add(() => {
            var autoRebuy = BuildingUtility.StateOf(baseState, config).AutoRebuy;
            if (rebuy.isOn != autoRebuy) rebuy.SetIsOnWithoutNotify(autoRebuy);
        });

        _updaters.Add(() => {
            var bonus = BuildingUtility.UnitBonus(Frame, baseState, unit.entityType);
            var health = Mathf.RoundToInt(unit.maxHealth * (1f + bonus.unitHealth));
            var damage = Mathf.RoundToInt(unit.damage * (1f + bonus.unitDamage));
            var onField = 0;
            foreach (var pair in Frame.Units) {
                if (pair.Value.IsAlive && pair.Value.Team == Team && pair.Value.ConfigId == unit.id) onField++;
            }

            SetText(stats,
                $"<b>{unit.Name}</b>\nЦена: {ResourceIcons.Format(ResourceUtility.PriceOf(unit))}   " +
                $"Содержание: {ResourceIcons.Format(ResourceType.Food, UpkeepUtility.Of(_simulation.World, unit))}/бой\nHP: {health}   Урон: {damage}\n" +
                $"В руке: {baseState.Hand.CountOf(unit.id)}   На поле: {onField}");

            var affordable = Affordable(unit, baseState);
            var max = Mathf.Max(1, affordable);
            if (!Mathf.Approximately(slider.maxValue, max)) slider.maxValue = max;
            _hireCount = Mathf.Clamp(_hireCount, 1, max);
            if (Mathf.RoundToInt(slider.value) != _hireCount) slider.SetValueWithoutNotify(_hireCount);
            slider.interactable = affordable > 1 && Frame.IsBuyPhase;

            SetText(countLabel,
                $"Количество: {_hireCount} (можно {affordable})\nВсего: {ResourceIcons.Format(ResourceUtility.PriceOf(unit), _hireCount)}");
            UiKit.SetLabel(hire, $"Нанять x{_hireCount}");
            hire.interactable = Frame.IsBuyPhase && affordable > 0;
        });
    }

    private static int Affordable(UnitConfig unit, BaseState baseState) {
        return baseState.Bank.MaxAffordable(ResourceUtility.PriceOf(unit), 99);
    }

    private void SetHireCount(int count, UnitConfig unit, BaseState baseState) {
        _hireCount = Mathf.Clamp(count, 1, Mathf.Max(1, Affordable(unit, baseState)));
    }

    // ---------- Мастерская башен ----------

    private void BuildTowersSection(BaseState baseState) {
        var section = Section("Слоты турелей");
        var slots = baseState.Slots ?? Array.Empty<Slot>();
        var baseConfig = Frame.FindConfig<BaseConfig>(baseState.ConfigId);
        var nextLocked = -1;
        for (var i = 0; i < slots.Length; i++) {
            if (!slots[i].IsActive) {
                nextLocked = i;
                break;
            }
        }

        for (var i = 0; i < slots.Length; i++) {
            var index = i;
            var slot = slots[i];
            var card = UiKit.Column(section, 3f, 5, new Color(1f, 1f, 1f, 0.05f)).transform;

            if (!slot.IsActive) {
                if (index != nextLocked || baseConfig == null) {
                    UiKit.Text(card, $"Слот {index + 1}: закрыт", 12f, FontStyles.Normal, UiKit.MutedText);
                    continue;
                }

                var cost = baseState.NextSlotCost(baseConfig, out _);
                UiKit.Text(card, $"Слот {index + 1}: закрыт", 12f);
                var open = UiKit.Button(card, $"Открыть слот — {ResourceIcons.Format(ResourceType.Food, cost)}",
                    () => _input.SendInput(new PlayerInput.BuySlot()));
                _updaters.Add(() => open.interactable = Frame.IsBuyPhase && baseState.Resources >= cost);
                continue;
            }

            if (slot.HasTurret) {
                var turret = Frame.FindConfig<TurretConfig>(slot.TurretConfigId);
                var row = UiKit.Row(card, 6f);
                UiKit.Icon(row.transform, turret != null ? UiKit.SpriteOf(turret.prefab) : null, 32f);
                UiKit.Text(row.transform, $"Слот {index + 1}: {(turret != null ? turret.Name : "турель")}", 12f);
                var refund = turret != null ? turret.cost / 2 : 0;
                var destroy = UiKit.Button(row.transform, $"Снести +{ResourceIcons.Format(ResourceType.Food, refund)}",
                    () => _input.SendInput(new PlayerInput.DestroyTurret(index)), UiKit.DangerButtonColor, 92f);
                _updaters.Add(() => destroy.interactable = Frame.IsBuyPhase);
                continue;
            }

            UiKit.Text(card, $"Слот {index + 1}: пусто — построить:", 12f);
            var any = false;
            foreach (EntityType type in Enum.GetValues(typeof(EntityType))) {
                var turretConfig = Frame.FindConfig<TurretConfig>(baseState.Epoch, type);
                if (turretConfig == null) continue;
                any = true;
                var row = UiKit.Row(card, 6f);
                UiKit.Icon(row.transform, UiKit.SpriteOf(turretConfig.prefab), 28f);
                var bonus = BuildingUtility.TurretBonus(Frame, baseState);
                UiKit.Text(row.transform,
                    $"{turretConfig.Name}\n<size=10>урон {Mathf.RoundToInt(turretConfig.damage * (1f + bonus.turretDamage))}, " +
                    $"дальность {turretConfig.attackRange * (1f + bonus.turretRange):0.#}</size>" +
                    (string.IsNullOrEmpty(turretConfig.description) ? "" : $"\n<size=10><i>{turretConfig.description}</i></size>") +
                    $"\n{ResourceIcons.Format(ResourceUtility.PriceOf(turretConfig))}",
                    12f);
                var turretPrice = ResourceUtility.PriceOf(turretConfig);
                // Цена — в тексте слева: в кнопку несколько ресурсов не помещаются
                var build = UiKit.Button(row.transform, "Построить",
                    () => _input.SendInput(new PlayerInput.BuildTurret(turretConfig.id, index)),
                    UiKit.AccentButtonColor, 78f);
                _updaters.Add(() => build.interactable = Frame.IsBuyPhase && baseState.Bank.CanAfford(turretPrice));
            }

            if (!any) UiKit.Text(card, "Нет турелей в этой эпохе", 11f, FontStyles.Normal, UiKit.MutedText);
        }
    }

    // ---------- Экономика ----------

    private void BuildEconomySection(BaseState baseState, BuildingConfig config) {
        var resource = config.resource;
        var section = Section($"Добыча: {ResourceIcons.Tag(resource)}");
        var label = UiKit.Text(section, "", 12f);
        _updaters.Add(() => {
            var own = BuildingUtility.TotalBonus(config, BuildingUtility.StateOf(baseState, config)).income;
            var buildings = BuildingUtility.IncomeBonus(Frame, baseState, resource);
            var baseIncome = 0;
            if (resource == ResourceType.Food) {
                var baseConfig = Frame.FindConfig<BaseConfig>(baseState.ConfigId);
                baseIncome = baseConfig != null ? baseConfig.incomePerPhase : 0;
            }

            SetText(label,
                $"Это здание: +{ResourceIcons.Format(resource, own)} за бой\n" +
                $"Всего за бой: <b>+{ResourceIcons.Format(resource, baseIncome + buildings)}</b>" +
                (baseIncome > 0 ? $" (база {baseIncome})" : "") +
                $"\nНа складе: {ResourceIcons.Format(resource, baseState.Bank[resource])}");
        });
    }

    // ---------- Лазарет ----------

    private void BuildInfirmarySection(BaseState baseState) {
        var section = Section("Лечение");
        var label = UiKit.Text(section, "", 12f);
        var heal = UiKit.Button(section, "", () => _input.SendInput(new PlayerInput.HealUnits()),
            UiKit.AccentButtonColor, -1f, 30f);
        var caption = heal.GetComponentInChildren<TMP_Text>();
        UiKit.Text(section, "Выжившие после боя сами не лечатся. Раненого нельзя вернуть в руку.", 11f,
            FontStyles.Italic, UiKit.MutedText);

        _updaters.Add(() => {
            var price = InfirmaryUtility.Price(Frame, baseState, out var wounded, out var missing);
            var factor = InfirmaryUtility.CostFactor(Frame, baseState);
            SetText(label, wounded == 0
                ? "Раненых нет."
                : $"Раненых: <b>{wounded}</b>, не хватает {missing} HP\n" +
                  $"Цена: {Mathf.RoundToInt(factor * 100f)}% цены юнита за полное лечение");

            var food = baseState.Resources;
            var text = wounded == 0 ? "Лечить некого"
                : food >= price ? $"Вылечить всех — {ResourceIcons.Format(ResourceType.Food, price)}"
                : $"Вылечить на {Mathf.FloorToInt(food * 100f / price)}% — {ResourceIcons.Format(ResourceType.Food, food)}";
            if (caption != null) SetText(caption, text);
            heal.interactable = Frame.IsBuyPhase && wounded > 0 && food > 0;
        });
    }

    // ---------- Архитектор ----------

    private void BuildArchitectSection(BaseState baseState) {
        var section = Section("Проекты");
        var buildings = Frame.Layout.Buildings;
        var any = false;
        for (var i = 0; i < buildings.Count; i++) {
            var bonusBuilding = buildings[i];
            if (bonusBuilding.kind != BuildingKind.Bonus) continue;
            if (!BuildingUtility.IsVisible(Frame, baseState, bonusBuilding)) continue;
            any = true;

            var state = BuildingUtility.StateOf(baseState, bonusBuilding);
            var card = UiKit.Column(section, 3f, 5, new Color(1f, 1f, 1f, 0.05f)).transform;
            UiKit.Text(card, bonusBuilding.Name, 13f, FontStyles.Bold);
            if (!string.IsNullOrEmpty(bonusBuilding.description)) {
                UiKit.Text(card, bonusBuilding.description, 11f, FontStyles.Italic, UiKit.MutedText);
            }

            if (state.IsBuilt) {
                UiKit.Text(card,
                    $"Построено ({BuildingConfig.TierName(state.DisplayTier(bonusBuilding))}). Нажмите на здание на базе, чтобы улучшить.",
                    11f, FontStyles.Normal, UiKit.GoodText);
                continue;
            }

            if (bonusBuilding.tiers == null || bonusBuilding.tiers.Length == 0) continue;
            var tier = bonusBuilding.tiers[0];
            var price = ResourceUtility.PriceOf(tier);
            UiKit.Text(card, tier.bonus.Describe(Income(bonusBuilding)), 12f, FontStyles.Normal, UiKit.GoodText);
            UiKit.Text(card, $"Цена: {ResourceIcons.Format(price)}", 11f, FontStyles.Normal, UiKit.MutedText);
            var requirement = UiKit.Text(card, "", 11f, FontStyles.Normal, UiKit.WarnText);
            var order = UiKit.Button(card, "Заказать",
                () => _input.SendInput(new PlayerInput.UpgradeBuilding(bonusBuilding.id)), UiKit.AccentButtonColor);
            _updaters.Add(() => {
                var reason = TierBlockReason(baseState, bonusBuilding, 0, tier.requiredEpoch, price);
                SetText(requirement, reason);
                order.interactable = reason.Length == 0;
            });
        }

        if (!any) UiKit.Text(section, "Нет доступных проектов в этой эпохе.", 12f, FontStyles.Normal, UiKit.MutedText);
    }

    private static void SetText(TMP_Text label, string text) {
        if (label.text != text) label.text = text;
        var visible = !string.IsNullOrEmpty(text);
        if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
    }
}
