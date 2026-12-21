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
            // Базовый доход + экономические и бонусные здания
            var income = config.incomePerPhase + BuildingUtility.IncomeBonus(_frame, state);
            state.Resources += income;
            state.ResourcesCollected += income;
        }
    }

    private void RewardKill(Frame fr) {
        while (_deaths.Count > 0) {
            var entityId = _deaths.Dequeue();
            if (!fr.TryGetUnit(entityId, out var unit, out var config)) continue;
            var enemyBase = fr.GetEnemyBase(unit);
            if (enemyBase == null) continue;
            enemyBase.Resources += config.cost;
            enemyBase.ResourcesCollected += config.cost;
        }
    }
}
