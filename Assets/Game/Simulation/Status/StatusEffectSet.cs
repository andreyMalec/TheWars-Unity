using System;
using System.Collections.Generic;

public sealed class StatusEffectSet {
    private readonly List<ActiveStatus> _statuses = new();
    private readonly StatSheet _stats;

    public IReadOnlyList<ActiveStatus> Statuses => _statuses;
    public bool BlocksMovement { get; private set; }
    public bool BlocksAttack { get; private set; }
    public bool Feared { get; private set; }
    public bool Charmed { get; private set; }

    public StatusEffectSet(StatSheet stats) {
        _stats = stats;
    }

    public bool Has(StatusEffectType type) {
        for (var i = 0; i < _statuses.Count; i++) {
            if (_statuses[i].Spec.Type == type) return true;
        }

        return false;
    }

    public bool Apply(in StatusEffectSpec spec, int sourceEntityId, int tick) {
        if (spec.DurationTicks <= 0) return false;

        for (var i = 0; i < _statuses.Count; i++) {
            var active = _statuses[i];
            if (active.Spec.Id != spec.Id) continue;

            if (spec.Stacking == StackingRule.Ignore) return false;

            if (spec.Stacking == StackingRule.Stack && active.Stacks < spec.MaxStacks) {
                active.Stacks++;
            }

            active.Spec = spec;
            active.ExpireTick = tick + spec.DurationTicks;
            if (spec.Type == StatusEffectType.DamageOverTime) {
                active.NextTickTick = tick + spec.PeriodTicks;
            }

            Rebuild();
            return true;
        }

        _statuses.Add(new ActiveStatus {
            Spec = spec,
            Stacks = 1,
            ExpireTick = tick + spec.DurationTicks,
            NextTickTick = tick + spec.PeriodTicks,
            AppliedTick = tick,
            SourceEntityId = sourceEntityId,
        });

        Rebuild();
        return true;
    }

    public StatusEffectSpec RemoveAt(int index) {
        var removed = _statuses[index].Spec;
        _statuses.RemoveAt(index);
        Rebuild();
        return removed;
    }

    public bool RemoveWhere(Predicate<StatusEffectSpec> match, List<StatusEffectSpec> removed) {
        var removedAny = false;

        for (var i = _statuses.Count - 1; i >= 0; i--) {
            var spec = _statuses[i].Spec;
            if (!match(spec)) continue;

            removed?.Add(spec);
            _statuses.RemoveAt(i);
            removedAny = true;
        }

        if (removedAny) Rebuild();
        return removedAny;
    }

    public void Clear() {
        if (_statuses.Count == 0) return;
        _statuses.Clear();
        Rebuild();
    }

    private void Rebuild() {
        _stats.RemoveModifiers(StatModifierSource.Status);

        BlocksMovement = false;
        BlocksAttack = false;
        Feared = false;
        Charmed = false;

        for (var i = 0; i < _statuses.Count; i++) {
            var active = _statuses[i];
            var spec = active.Spec;

            if (spec.Type == StatusEffectType.Fear) Feared = true;
            if (spec.Type == StatusEffectType.Charm) Charmed = true;

            if ((spec.Flags & StatusFlags.BlockMovement) != 0) BlocksMovement = true;
            if ((spec.Flags & StatusFlags.BlockAttack) != 0) BlocksAttack = true;

            if (spec.ModifierValue != 0f) {
                _stats.AddModifier(new StatModifier(
                    spec.Stat,
                    spec.ModifierMode,
                    spec.ModifierValue * active.Stacks,
                    StatModifierSource.Status));
            }
        }
    }
}
