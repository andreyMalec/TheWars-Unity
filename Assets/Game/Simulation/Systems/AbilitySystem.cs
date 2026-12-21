using System.Collections.Generic;
using UnityEngine;

public sealed class AbilitySystem : ISystem, IEventListener<UnitEvent>, IEventListener<PhaseEvent> {
    private enum RawKind {
        DamageTaken,
        AttackExecuted,
        Died,
        Spawned,
        CorpseCrossed,
        CorpseConsumed,
    }

    private readonly struct RawEvent {
        public readonly RawKind Kind;
        public readonly int EntityId;
        public readonly int OtherEntityId;
        public readonly Team Team;

        public RawEvent(RawKind kind, int entityId, int otherEntityId, Team team = Team.Left) {
            Kind = kind;
            EntityId = entityId;
            OtherEntityId = otherEntityId;
            Team = team;
        }
    }

    // Юниты, получившие урон в этом тике (для триггера OnHit)
    private readonly HashSet<int> _damagedThisTick = new();
    private readonly HashSet<int> _damagedBuffer = new();

    // События приходят между запусками систем: копим и разбираем в следующем Run
    private readonly List<RawEvent> _pending = new();
    private readonly List<RawEvent> _events = new();
    private readonly List<AbilityEvent> _unitEvents = new();
    // Снимок юнитов тика: действия (призыв) могут добавлять юнитов во время обхода
    private readonly List<UnitState> _unitsSnapshot = new();

    // Бой только что начался: в ближайшем тике всем юнитам придёт событие BattleStarted
    private bool _battleStarted;

    public void Init(Simulation simulation) {
        simulation.Events.Subscribe((IEventListener<UnitEvent>)this);
        simulation.Events.Subscribe((IEventListener<PhaseEvent>)this);
    }

    public void OnEvent(PhaseEvent e) {
        _battleStarted = e.Phase == GamePhase.Battle;
    }

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) {
            _pending.Clear();
            _damagedThisTick.Clear();
            return;
        }

        TickInvisibility(s, fr);
        TickAbilityTriggers(s, fr);
    }

    public void OnEvent(UnitEvent e) {
        switch (e) {
            case UnitEvent.DamageTaken damage:
                _damagedThisTick.Add(damage.EntityId);
                _pending.Add(new RawEvent(RawKind.DamageTaken, damage.EntityId, damage.SourceEntityId));
                break;
            case UnitEvent.AttackExecuted attack:
                _pending.Add(new RawEvent(RawKind.AttackExecuted, attack.EntityId, attack.TargetEntityId));
                break;
            case UnitEvent.Died died:
                _pending.Add(new RawEvent(RawKind.Died, died.EntityId, died.KillerEntityId, died.Team));
                break;
            case UnitEvent.Spawned spawned:
                _pending.Add(new RawEvent(RawKind.Spawned, spawned.EntityId, 0));
                break;
            case UnitEvent.CorpseCrossed crossed:
                _pending.Add(new RawEvent(RawKind.CorpseCrossed, crossed.EntityId, crossed.CorpseEntityId));
                break;
            case UnitEvent.CorpseConsumed consumed:
                _pending.Add(new RawEvent(RawKind.CorpseConsumed, consumed.EntityId, consumed.CorpseEntityId));
                break;
        }
    }

    private void TickAbilityTriggers(Simulation s, Frame fr) {
        // События урона приходят между запусками систем: снимок и очистка
        _damagedBuffer.Clear();
        foreach (var id in _damagedThisTick) {
            _damagedBuffer.Add(id);
        }

        _damagedThisTick.Clear();

        _events.Clear();
        _events.AddRange(_pending);
        _pending.Clear();

        var battleStarted = _battleStarted;
        _battleStarted = false;

        if (fr.Units.Count == 0) return;

        _unitsSnapshot.Clear();
        foreach (var pair in fr.Units) {
            _unitsSnapshot.Add(pair.Value);
        }

        for (var u = 0; u < _unitsSnapshot.Count; u++) {
            var unit = _unitsSnapshot[u];
            if (!unit.IsAlive) continue;

            CollectUnitEvents(fr, unit);
            if (battleStarted) _unitEvents.Add(new AbilityEvent(AbilityEventKind.BattleStarted, 0));

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;

            var hitThisTick = _damagedBuffer.Contains(unit.Id);

            if (config.abilityConfigs != null) {
                for (var i = 0; i < config.abilityConfigs.Length; i++) {
                    TickAbility(s, fr, unit, config.abilityConfigs[i], hitThisTick);
                }
            }

            // Способности, полученные во время боя (Вдохновлённый)
            var extra = unit.Abilities.ExtraConfigs;
            for (var i = 0; i < extra.Count; i++) {
                TickAbility(s, fr, unit, extra[i], hitThisTick);
            }
        }
    }

    private void TickAbility(Simulation s, Frame fr, UnitState unit, AbilityConfig ability, bool hitThisTick) {
        if (ability == null || ability.trigger == null || ability.action == null) return;
        // Сломленный (Break) отключает способность
        if (unit.Abilities.IsConfigSuppressed(ability.id)) return;

        if (!unit.AbilityRuntimes.TryGetValue(ability.id, out var runtime)) {
            runtime = new AbilityTriggerRuntime();
            unit.AbilityRuntimes[ability.id] = runtime;
        }

        var ctx = new AbilityTriggerContext(s, fr, unit, runtime, hitThisTick, _unitEvents);
        if (!ability.trigger.ShouldFire(ctx)) return;

        ability.trigger.OnFired(ctx);
        runtime.Fired = true;
        SimLog.Log(LogCategory.Trigger,
            $"{SimLog.Name(unit)}: способность {ability.name} сработала ({ability.trigger.GetType().Name}" +
            $"{(runtime.EventEntityId != 0 ? ", событие от " + SimLog.Name(runtime.EventEntityId) : "")}) -> {ability.action.GetType().Name}");
        ability.action.Execute(s, fr, unit, runtime);
    }

    /** Переводит события тика в события относительно конкретного юнита. */
    private void CollectUnitEvents(Frame fr, UnitState unit) {
        _unitEvents.Clear();

        if (unit.TargetEntityId != unit.TrackedTargetId) {
            if (unit.TargetEntityId != 0) {
                _unitEvents.Add(new AbilityEvent(AbilityEventKind.TargetChanged, unit.TargetEntityId));
            }

            unit.TrackedTargetId = unit.TargetEntityId;
        }

        for (var i = 0; i < _events.Count; i++) {
            var e = _events[i];

            switch (e.Kind) {
                case RawKind.DamageTaken:
                    if (e.EntityId == unit.Id) {
                        _unitEvents.Add(new AbilityEvent(AbilityEventKind.DamageTaken, e.OtherEntityId));
                    }

                    break;
                case RawKind.AttackExecuted:
                    if (e.EntityId == unit.Id) {
                        _unitEvents.Add(new AbilityEvent(AbilityEventKind.AttackLanded, e.OtherEntityId));
                    }

                    break;
                case RawKind.CorpseCrossed:
                    if (e.EntityId == unit.Id) {
                        _unitEvents.Add(new AbilityEvent(AbilityEventKind.CorpseCrossed, e.OtherEntityId));
                    }

                    break;
                case RawKind.CorpseConsumed:
                    if (e.EntityId == unit.Id) {
                        _unitEvents.Add(new AbilityEvent(AbilityEventKind.CorpseConsumed, e.OtherEntityId));
                    }

                    break;
                case RawKind.Died:
                    if (e.EntityId == unit.Id) break;

                    var ally = e.Team == unit.Team;
                    _unitEvents.Add(new AbilityEvent(AbilityEventKind.AnyDied, e.EntityId));
                    _unitEvents.Add(new AbilityEvent(
                        ally ? AbilityEventKind.AllyDied : AbilityEventKind.EnemyDied, e.EntityId));
                    if (!ally && e.OtherEntityId == unit.Id) {
                        _unitEvents.Add(new AbilityEvent(AbilityEventKind.KilledEnemy, e.EntityId));
                    }

                    break;
                case RawKind.Spawned:
                    if (e.EntityId == unit.Id) break;
                    if (!fr.TryFindUnit(e.EntityId, out var spawned)) break;

                    _unitEvents.Add(new AbilityEvent(
                        spawned.Team == unit.Team ? AbilityEventKind.AllyAppeared : AbilityEventKind.EnemyAppeared,
                        e.EntityId));
                    break;
            }
        }
    }

    private void TickInvisibility(Simulation s, Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var abilities = unit.Abilities;
            if (!abilities.Has(UnitAbility.Invisible)) continue;
            if (abilities.InvisibleUntilTick == 0) continue;
            if (fr.Tick < abilities.InvisibleUntilTick) continue;

            abilities.InvisibleUntilTick = 0;
            SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} выходит из невидимости");
            TryAssassinate(s, fr, unit);
        }
    }

    private void TryAssassinate(Simulation s, Frame fr, UnitState unit) {
        var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
        UnitState best = null;
        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (other.Team == unit.Team || !other.IsAlive) continue;
            if (!fr.IsInRange(unit.Position, other, config.attackRangeMelee)) continue;

            var distanceSqr = (other.Position - unit.Position).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = other;
            bestDistanceSqr = distanceSqr;
        }

        if (best == null) return;

        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} убийство из невидимости: {SimLog.Name(best)}");
        s.DamageRequests.Enqueue(new DamageRequest {
            SourceEntityId = unit.Id,
            TargetEntityId = best.Id,
            Amount = best.Health,
            Source = DamageSource.Instant,
            Side = AffectSide.Enemies,
        });
    }
}
