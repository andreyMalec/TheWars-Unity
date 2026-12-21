using System.Collections.Generic;

public sealed class StatusSystem : ISystem, IEventListener<UnitEvent> {
    private readonly List<StatusEffectSpec> _removed = new();
    private Simulation _simulation;

    public void Init(Simulation simulation) {
        _simulation = simulation;
        simulation.Events.Subscribe(this);
    }

    public void Run(Simulation s, Frame fr) {
        ApplyRequests(s, fr);
        if (!fr.IsBattlePhase) return;
        TickStatuses(s, fr);
        ReconcileControlEffects(fr);
    }

    /**
     * Charm подменяет команду юнита (он идёт и атакует как противник), Fear разворачивает движение.
     * Здесь же отслеживается окончание этих эффектов, чтобы юнит разошёлся с соседями.
     */
    private static void ReconcileControlEffects(Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var charmed = unit.Statuses.Charmed;
            if (charmed && !unit.CharmedByStatus) {
                unit.CharmOriginalTeam = unit.Team;
                unit.Team = Opposite(unit.Team);
                unit.CharmedByStatus = true;
                SimLog.Log(LogCategory.Status, $"{SimLog.Name(unit)} очарован: переходит на сторону {unit.Team}");
            } else if (!charmed && unit.CharmedByStatus) {
                unit.Team = unit.CharmOriginalTeam;
                unit.CharmedByStatus = false;
                unit.NeedsSeparation = true;
                SimLog.Log(LogCategory.Status, $"{SimLog.Name(unit)} очарование закончилось: возвращается к {unit.Team}");
            }

            var feared = unit.Statuses.Feared;
            if (unit.WasFeared && !feared) {
                unit.NeedsSeparation = true;
                SimLog.Log(LogCategory.Status, $"{SimLog.Name(unit)} страх закончился");
            }

            unit.WasFeared = feared;
        }
    }

    private static Team Opposite(Team team) {
        return team == Team.Left ? Team.Right : Team.Left;
    }

    public void OnEvent(UnitEvent e) {
        switch (e) {
            // Сон прерывается полученным уроном
            case UnitEvent.DamageTaken damage: {
                if (!_simulation.Frame.TryFindUnit(damage.EntityId, out var unit)) return;

                _removed.Clear();
                if (!unit.Statuses.RemoveWhere(IsSleep, _removed)) return;
                SimLog.Log(LogCategory.Status, $"{SimLog.Name(unit)} проснулся от удара {SimLog.Name(damage.SourceEntityId)}");
                PublishRemoved(_simulation, unit.Id);
                break;
            }
            // Кровотечение: урон за каждую атаку
            case UnitEvent.AttackExecuted attack: {
                if (!_simulation.Frame.TryFindUnit(attack.EntityId, out var unit)) return;
                EnqueueBleedDamage(_simulation, unit);
                break;
            }
        }
    }

    private static void EnqueueBleedDamage(Simulation s, UnitState unit) {
        var statuses = unit.Statuses.Statuses;
        for (var i = 0; i < statuses.Count; i++) {
            var active = statuses[i];
            if (active.Spec.Type != StatusEffectType.Bleed) continue;

            var damage = active.Spec.DamagePerPeriod * active.Stacks;
            if (damage <= 0) continue;

            SimLog.Log(LogCategory.Status,
                $"{SimLog.Name(unit)} кровотечение [{active.Spec.Name}] от атаки: {damage} урона");
            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = active.SourceEntityId,
                TargetEntityId = unit.Id,
                Amount = damage,
                Source = DamageSource.Instant,
                Side = active.Spec.Side,
            });
        }
    }

    private void ApplyRequests(Simulation s, Frame fr) {
        while (s.StatusRequests.Count > 0) {
            var request = s.StatusRequests.Dequeue();
            if (!fr.TryFindUnit(request.TargetEntityId, out var unit)) continue;
            if (!unit.IsAlive) continue;
            if (!IsSideAllowed(fr, request.SourceEntityId, request.Spec.Side, unit.Team)) {
                SimLog.Log(LogCategory.Status,
                    $"{request.Spec.Type} [{request.Spec.Name}] от {SimLog.Name(request.SourceEntityId)} не наложен на {SimLog.Name(unit)}: сторона {request.Spec.Side} не подходит");
                continue;
            }

            if (!unit.Statuses.Apply(request.Spec, request.SourceEntityId, fr.Tick)) {
                SimLog.Log(LogCategory.Status,
                    $"{request.Spec.Type} [{request.Spec.Name}] на {SimLog.Name(unit)} проигнорирован (Stacking={request.Spec.Stacking})");
                continue;
            }

            var applied = unit.Statuses.Find(request.Spec.Id);
            SimLog.Log(LogCategory.Status,
                $"{SimLog.Name(unit)} получил {request.Spec.Type} [{request.Spec.Name}] от {SimLog.Name(request.SourceEntityId)}: стаки {applied?.Stacks}, {request.Spec.DurationTicks} тиков");

            if (request.Spec.Type == StatusEffectType.Break) {
                ChooseBreakTarget(fr, unit, request.Spec);
                if (applied != null) {
                    SimLog.Log(LogCategory.Status,
                        $"{SimLog.Name(unit)} сломлен: отключено {(applied.BrokenAbility != UnitAbility.None ? applied.BrokenAbility.ToString() : "")}{(applied.BrokenAbilityConfig != default ? "ability config " + applied.BrokenAbilityConfig : "")}{(applied.BrokenAbility == UnitAbility.None && applied.BrokenAbilityConfig == default ? "ничего (нет способностей)" : "")}");
                }
            }

            s.Events.Publish(new UnitEvent.StatusApplied(unit.Id, request.Spec.Type, request.Spec.Id));
        }
    }

    /**
     * Break отключает одну способность: заданную в статусе, либо одну из имеющихся у юнита
     * (флаговые способности и Ability Configs), ещё не отключённых. Выбор детерминированный.
     */
    private static void ChooseBreakTarget(Frame fr, UnitState unit, in StatusEffectSpec spec) {
        var active = unit.Statuses.Find(spec.Id);
        if (active == null) return;
        // Повторное наложение (refresh/stack) не меняет уже выбранную способность
        if (active.BrokenAbility != UnitAbility.None || active.BrokenAbilityConfig != default) return;

        if (spec.BreakAbility != UnitAbility.None) {
            unit.Statuses.SetBreakTarget(active, spec.BreakAbility, default);
            return;
        }

        var abilities = unit.Abilities;
        var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
        var candidates = 0;

        for (var bit = 1; bit != 0 && bit <= (int)abilities.Flags; bit <<= 1) {
            if (abilities.Has((UnitAbility)bit)) candidates++;
        }

        var configs = config != null ? config.abilityConfigs : null;
        candidates += CountConfigs(configs, abilities);
        candidates += CountConfigs(abilities.ExtraConfigs, abilities);
        if (candidates == 0) return;

        var pick = SimRandom.Range(fr.Tick, unit.Id, RandomSalt.Break, candidates);

        for (var bit = 1; bit != 0 && bit <= (int)abilities.Flags; bit <<= 1) {
            if (!abilities.Has((UnitAbility)bit)) continue;
            if (pick-- == 0) {
                unit.Statuses.SetBreakTarget(active, (UnitAbility)bit, default);
                return;
            }
        }

        if (TryPickConfig(configs, abilities, ref pick, out var picked) ||
            TryPickConfig(abilities.ExtraConfigs, abilities, ref pick, out picked)) {
            unit.Statuses.SetBreakTarget(active, UnitAbility.None, picked);
        }
    }

    private static int CountConfigs(System.Collections.Generic.IReadOnlyList<AbilityConfig> configs, AbilityState abilities) {
        if (configs == null) return 0;
        var count = 0;
        for (var i = 0; i < configs.Count; i++) {
            if (configs[i] != null && !abilities.IsConfigSuppressed(configs[i].id)) count++;
        }

        return count;
    }

    private static bool TryPickConfig(
        System.Collections.Generic.IReadOnlyList<AbilityConfig> configs, AbilityState abilities, ref int pick, out ConfigId picked
    ) {
        picked = default;
        if (configs == null) return false;

        for (var i = 0; i < configs.Count; i++) {
            if (configs[i] == null || abilities.IsConfigSuppressed(configs[i].id)) continue;
            if (pick-- == 0) {
                picked = configs[i].id;
                return true;
            }
        }

        return false;
    }

    private static bool IsSideAllowed(Frame fr, int sourceEntityId, AffectSide side, Team targetTeam) {
        if (!fr.TryGetEntityTeam(sourceEntityId, out var sourceTeam)) {
            return true;
        }

        return AffectSideUtility.Allows(side, sourceTeam, targetTeam);
    }

    private void TickStatuses(Simulation s, Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;
            if (unit.Statuses.Statuses.Count == 0) continue;

            _removed.Clear();
            TickUnitStatuses(s, fr, unit);
            PublishRemoved(s, unit.Id);
        }
    }

    private void TickUnitStatuses(Simulation s, Frame fr, UnitState unit) {
        var statuses = unit.Statuses.Statuses;

        for (var i = statuses.Count - 1; i >= 0; i--) {
            var active = statuses[i];

            if (fr.Tick >= active.ExpireTick) {
                var expired = unit.Statuses.RemoveAt(i);
                SimLog.Log(LogCategory.Status, $"{SimLog.Name(unit)}: {expired.Type} [{expired.Name}] истёк");
                _removed.Add(expired);
                continue;
            }

            if (!active.Spec.IsPeriodicDamage) continue;
            if (active.Spec.PeriodTicks <= 0) continue;

            // Кровотечение тикает только пока юнит движется: стоя на месте, период "замирает"
            if (active.Spec.Type == StatusEffectType.Bleed && !unit.IsMoving) {
                if (active.NextTickTick <= fr.Tick) active.NextTickTick = fr.Tick + 1;
                continue;
            }

            while (fr.Tick >= active.NextTickTick) {
                var damage = active.Spec.DamagePerPeriod * active.Stacks;
                if (damage > 0) {
                    SimLog.Log(LogCategory.Status,
                        $"{SimLog.Name(unit)} {active.Spec.Type} [{active.Spec.Name}] x{active.Stacks}: {damage} периодического урона");
                    s.DamageRequests.Enqueue(new DamageRequest {
                        SourceEntityId = active.SourceEntityId,
                        TargetEntityId = unit.Id,
                        Amount = damage,
                        Source = DamageSource.Instant,
                        Side = active.Spec.Side,
                    });
                }

                if (active.Spec.Type == StatusEffectType.Burning) {
                    SpreadBurning(s, fr, unit, active);
                }

                active.NextTickTick += active.Spec.PeriodTicks;
            }
        }
    }

    /**
     * Горение перекидывается на соседей с тегом spreadTag (например, Масло), если на них ещё нет этого статуса.
     * Источник сохраняется, поэтому распространение подчиняется той же стороне (Side), что и исходный статус.
     */
    private static void SpreadBurning(Simulation s, Frame fr, UnitState unit, ActiveStatus active) {
        var spec = active.Spec;
        if (spec.SpreadRadius <= 0f || spec.SpreadTag == null) return;

        var radiusSqr = spec.SpreadRadius * spec.SpreadRadius;
        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (other == unit || !other.IsAlive) continue;
            if (!other.Tags.Has(spec.SpreadTag)) continue;
            if (other.Statuses.Has(spec.Id)) continue;
            if (other.Position.FlatSqrDistanceTo(unit.Position) > radiusSqr) continue;

            SimLog.Log(LogCategory.Status,
                $"Горение [{spec.Name}] перекидывается с {SimLog.Name(unit)} на {SimLog.Name(other)} (тег {spec.SpreadTag})");
            s.StatusRequests.Enqueue(new StatusRequest {
                SourceEntityId = active.SourceEntityId,
                TargetEntityId = other.Id,
                Spec = spec,
            });
        }
    }

    private void PublishRemoved(Simulation s, int entityId) {
        for (var i = 0; i < _removed.Count; i++) {
            s.Events.Publish(new UnitEvent.StatusRemoved(entityId, _removed[i].Type, _removed[i].Id));
        }

        _removed.Clear();
    }

    private static bool IsSleep(StatusEffectSpec spec) {
        return spec.Type == StatusEffectType.Sleep && spec.WakesOnDamage;
    }
}
