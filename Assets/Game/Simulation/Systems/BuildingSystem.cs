using UnityEngine;

/// <summary>
/// Здания базы:
///   - постройка (T0), улучшение (T1, T2...) и выбор специализации — только в фазе закупки;
///   - бонусные здания заказываются у архитектора (нужен его тир);
///   - учёт погибших в бою юнитов и их автоматическая докупка в начале закупки
///     (юнит сразу встаёт на свою клетку, если она свободна).
/// </summary>
public sealed class BuildingSystem : ISystem, IEventListener<UnitEvent>, IEventListener<PhaseEvent> {
    private Frame _frame;
    private bool _rebuyPending;

    public void Init(Simulation simulation) {
        _frame = simulation.Frame;
        simulation.Events.Subscribe((IEventListener<UnitEvent>)this);
        simulation.Events.Subscribe((IEventListener<PhaseEvent>)this);
    }

    public void Run(Simulation s, Frame fr) {
        _frame = fr;

        while (s.BuildingRequests.Count > 0) {
            Process(fr, s.BuildingRequests.Dequeue());
        }

        if (_rebuyPending && fr.IsBuyPhase) {
            _rebuyPending = false;
            foreach (var pair in fr.Bases) {
                RebuyLostUnits(fr, pair.Value);
            }
        }
    }

    public void OnEvent(UnitEvent e) {
        if (e is not UnitEvent.Died died || _frame == null || !_frame.IsBattlePhase) return;
        if (!_frame.TryFindUnit(died.EntityId, out var unit)) return;
        // Воскрешённые без своей клетки живут только до конца боя — их не докупаем
        if (unit.Temporary) return;
        if (!_frame.TryFindBaseByTeam(died.Team, out var baseState)) return;

        var config = _frame.FindConfig<UnitConfig>(unit.ConfigId);
        if (config == null) return;

        baseState.LostUnits.Add(new LostUnit {
            UnitId = unit.Id,
            UnitConfigId = unit.ConfigId,
            UnitType = config.entityType,
            HomeCell = unit.HomeCell,
        });
    }

    public void OnEvent(PhaseEvent e) {
        if (_frame == null) return;
        if (e.Phase == GamePhase.Battle) {
            foreach (var pair in _frame.Bases) {
                pair.Value.LostUnits.Clear();
            }
        } else {
            _rebuyPending = true;
        }
    }

    // ---------- Заявки ----------

    private static void Process(Frame fr, BuildingRequest request) {
        if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) return;
        var config = fr.Layout.Find(request.BuildingConfigId);
        if (config == null) return;
        if (!BuildingUtility.IsVisible(fr, baseState, config)) return;

        switch (request.Action) {
            case BuildingAction.Upgrade:
                if (fr.IsBuyPhase) Upgrade(fr, baseState, config);
                break;
            case BuildingAction.Specialize:
                if (fr.IsBuyPhase) Specialize(fr, baseState, config, request.Value);
                break;
            case BuildingAction.Heal:
                if (fr.IsBuyPhase && config.kind == BuildingKind.Infirmary) InfirmaryUtility.HealAll(fr, baseState);
                break;
            case BuildingAction.AutoRebuy:
                if (config.kind != BuildingKind.Units) return;
                // Версию не трогаем: переключатель не меняет вид здания и не должен пересобирать интерфейс
                baseState.GetOrCreateBuilding(config.id).AutoRebuy = request.Value != 0;
                break;
        }
    }

    private static void Upgrade(Frame fr, BaseState baseState, BuildingConfig config) {
        if (config.tiers == null || config.tiers.Length == 0) return;

        var state = BuildingUtility.StateOf(baseState, config);
        var next = state.Tier + 1;
        if (next >= config.tiers.Length) return;

        // Бонусное здание заказывается у архитектора
        if (next == 0 && config.kind == BuildingKind.Bonus && !BuildingUtility.CanOrderBonus(fr, baseState, config)) {
            return;
        }

        var tier = config.tiers[next];
        if (!BuildingUtility.IsEpochReached(fr, baseState, tier.requiredEpoch)) return;
        if (!baseState.Bank.TryPay(ResourceUtility.PriceOf(tier))) return;

        baseState.GetOrCreateBuilding(config.id).Tier = next;
        baseState.BuildingsVersion++;
        SimLog.Log(LogCategory.Phase, $"{baseState.Team}: {config.Name} -> {BuildingConfig.TierName(next)}");
        BuildingUtility.RefreshTeam(fr, baseState.Team);
    }

    private static void Specialize(Frame fr, BaseState baseState, BuildingConfig config, int index) {
        if (!config.IsSpecializationAvailable(index, baseState.Epoch)) return;

        var state = BuildingUtility.StateOf(baseState, config);
        if (state.IsSpecialized || state.Tier < config.specializationMinTier) return;

        var spec = config.specializations[index];
        if (!baseState.Bank.TryPay(ResourceUtility.PriceOf(spec))) return;

        baseState.GetOrCreateBuilding(config.id).Specialization = index;
        baseState.BuildingsVersion++;
        SimLog.Log(LogCategory.Phase, $"{baseState.Team}: {config.Name} -> специализация {spec.name}");
        BuildingUtility.RefreshTeam(fr, baseState.Team);
    }

    // ---------- Докупка погибших ----------

    private static void RebuyLostUnits(Frame fr, BaseState baseState) {
        var lost = baseState.LostUnits;
        for (var i = 0; i < lost.Count; i++) {
            var entry = lost[i];
            // Юнит мог быть воскрешён и пережить бой
            if (fr.TryFindUnit(entry.UnitId, out var original) && original.IsAlive) continue;

            var building = fr.Layout.FindUnitBuilding(entry.UnitType);
            if (building == null || !BuildingUtility.IsActive(fr, baseState, building)) continue;
            if (!BuildingUtility.StateOf(baseState, building).AutoRebuy) continue;

            // Казарма нанимает юнита текущей эпохи; если его нет — того же, что погиб
            var config = BuildingUtility.HiredUnit(fr, baseState, building) ??
                         fr.FindConfig<UnitConfig>(entry.UnitConfigId);
            if (config == null) continue;
            var price = ResourceUtility.PriceOf(config);

            GridCoord cell;
            if (UnitDeployUtility.CanDeploy(fr, baseState.Team, entry.HomeCell)) {
                cell = entry.HomeCell;
            } else if (!UnitDeployUtility.TryFindFirstFreeCell(fr, baseState.Team, out cell)) {
                // Поле заполнено — купленный юнит уходит в руку
                if (baseState.Bank.TryPay(price)) baseState.Hand.Add(config.id);
                continue;
            }

            if (!baseState.Bank.TryPay(price)) continue;
            var unit = UnitDeployUtility.CreateUnit(fr, baseState.Team, config, cell);
            fr.AddUnit(unit);
            SimLog.Log(LogCategory.Phase, $"{baseState.Team}: докуплен {config.name} на клетку {cell}");
        }

        lost.Clear();
    }
}
