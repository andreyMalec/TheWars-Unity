using System.Collections.Generic;
using UnityEngine;

public sealed class EconomySystem : ISystem, IEventListener<UnitEvent> {
    private float _secondTimer;
    private readonly Queue<int> _deaths = new();

    public void Init(Simulation simulation) {
        simulation.Events.Subscribe(this);
    }

    public void Run(Simulation s, Frame fr) {
        RewardKill(fr);

        var dt = fr.DeltaTime;
        _secondTimer += dt;
        if (_secondTimer < 1f) return;
        _secondTimer -= 1f;

        foreach (var pair in fr.Bases) {
            var state = pair.Value;
            var config = fr.FindConfig<BaseConfig>(state.ConfigId);
            state.Resources += config.incomePerSecond;
            state.ResourcesCollected += config.incomePerSecond;
            // Debug.Log(
            //     $"[EconomySystem] Base (Team {state.Team}) generated {config.IncomePerTick} resources. Total: {state.Resources}");
        }
    }

    private void RewardKill(Frame fr) {
        while (_deaths.Count > 0) {
            var entityId = _deaths.Dequeue();
            fr.TryGetUnit(entityId, out var unit, out var config);
            var enemyBase = fr.GetEnemyBase(unit);
            enemyBase.Resources += config.cost;
            enemyBase.ResourcesCollected += config.cost;
        }
    }

    public void OnEvent(UnitEvent e) {
        if (e is UnitEvent.DeathStarted death) {
            _deaths.Enqueue(death.EntityId);
        }
    }
}