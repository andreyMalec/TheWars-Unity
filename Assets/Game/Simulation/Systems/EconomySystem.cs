using System.Collections.Generic;

/// <summary>
/// Экономика: награды за убийства юнитов и доход после фазы боя.
/// </summary>
public sealed class EconomySystem : ISystem, IEventListener<UnitEvent>, IEventListener<PhaseEvent> {
    private readonly Queue<int> _deaths = new();
    private Frame _frame;

    public void Init(Simulation simulation) {
        simulation.Events.Subscribe((IEventListener<UnitEvent>)this);
        simulation.Events.Subscribe((IEventListener<PhaseEvent>)this);
    }

    public void Run(Simulation s, Frame fr) {
        _frame = fr;
        RewardKill(fr);
    }

    public void OnEvent(UnitEvent e) {
        if (e is UnitEvent.DeathStarted death) {
            _deaths.Enqueue(death.EntityId);
        }
    }

    public void OnEvent(PhaseEvent e) {
        if (e.Phase != GamePhase.Buy) return;
        // Фаза боя закончилась — выплачиваем доход каждой базе
        if (_frame == null) return;
        foreach (var pair in _frame.Bases) {
            var state = pair.Value;
            var config = _frame.FindConfig<BaseConfig>(state.ConfigId);
            if (config == null) continue;
            // Базовый доход еды + добыча зданий по каждому ресурсу (прошлые эпохи тоже добываются)
            var food = config.incomePerPhase + BuildingUtility.IncomeBonus(_frame, state, ResourceType.Food);
            state.Resources += food;
            state.ResourcesCollected += food;
            for (var i = 1; i < ResourceBank.Count; i++) {
                var type = (ResourceType)i;
                state.Bank.Add(type, BuildingUtility.IncomeBonus(_frame, state, type));
            }
        }
    }

    private void RewardKill(Frame fr) {
        while (_deaths.Count > 0) {
            var entityId = _deaths.Dequeue();
            if (!fr.TryGetUnit(entityId, out var unit, out var config)) continue;
            // Призванные не дают награды
            if (unit.IsSummoned) continue;
            var enemyBase = fr.GetEnemyBase(unit);
            if (enemyBase == null) continue;
            enemyBase.Resources += config.cost;
            enemyBase.ResourcesCollected += config.cost;
        }
    }
}
