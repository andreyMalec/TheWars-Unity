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
        TickStatuses(s, fr);
    }

    public void OnEvent(UnitEvent e) {
        // Сон прерывается полученным уроном
        if (e is not UnitEvent.DamageTaken damage) return;
        if (!_simulation.Frame.TryFindUnit(damage.EntityId, out var unit)) return;

        _removed.Clear();
        if (!unit.Statuses.RemoveWhere(IsSleep, _removed)) return;
        PublishRemoved(_simulation, unit.Id);
    }

    private void ApplyRequests(Simulation s, Frame fr) {
        while (s.StatusRequests.Count > 0) {
            var request = s.StatusRequests.Dequeue();
            if (!fr.TryFindUnit(request.TargetEntityId, out var unit)) continue;
            if (!unit.IsAlive) continue;
            if (!unit.Statuses.Apply(request.Spec, request.SourceEntityId, fr.Tick)) continue;

            s.Events.Publish(new UnitEvent.StatusApplied(unit.Id, request.Spec.Type, request.Spec.Id));
        }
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
                _removed.Add(unit.Statuses.RemoveAt(i));
                continue;
            }

            if (active.Spec.Type != StatusEffectType.DamageOverTime) continue;
            if (active.Spec.PeriodTicks <= 0) continue;

            while (fr.Tick >= active.NextTickTick) {
                var damage = active.Spec.DamagePerPeriod * active.Stacks;
                if (damage > 0) {
                    s.DamageRequests.Enqueue(new DamageRequest {
                        SourceEntityId = active.SourceEntityId,
                        TargetEntityId = unit.Id,
                        Amount = damage,
                        Source = DamageSource.Instant,
                    });
                }

                active.NextTickTick += active.Spec.PeriodTicks;
            }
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
