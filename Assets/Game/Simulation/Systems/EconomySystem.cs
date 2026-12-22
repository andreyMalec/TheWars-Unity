using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Экономика: награды за убийства юнитов и доход после фазы боя.
/// Награда за убийство — цена юнита в еде x доля x камбэк-множитель: убивать юнитов более богатого
/// противника выгоднее, более бедного — менее выгодно (см. EconomyUtility). Прогресс эпохи
/// (ResourcesCollected) растёт на полную цену юнита, без множителя.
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
        RewardKill(s, fr);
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

    private void RewardKill(Simulation s, Frame fr) {
        while (_deaths.Count > 0) {
            var entityId = _deaths.Dequeue();
            if (!fr.TryGetUnit(entityId, out var unit, out var config)) continue;
            // Призванные не дают награды
            if (unit.IsSummoned) continue;
            var killerBase = fr.GetEnemyBase(unit);
            if (killerBase == null) continue;
            var victimTeam = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
            if (!fr.TryFindBaseByTeam(victimTeam, out var victimBase)) continue;

            var multiplier = EconomyUtility.ComebackMultiplier(s, fr, killerBase, victimBase);
            var reward = Mathf.RoundToInt(config.cost * EconomyUtility.KillRewardShare(s.World) * multiplier);
            killerBase.Resources += reward;
            killerBase.ResourcesCollected += config.cost;
            SimLog.Log(LogCategory.Death,
                $"Награда {killerBase.Team} за {SimLog.Name(unit)}: {reward} еды (x{multiplier:0.00} камбэк)");
        }
    }
}
