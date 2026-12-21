using System;
using System.Collections.Generic;

public sealed class StatusEffectSet {
    private readonly List<ActiveStatus> _statuses = new();
    private readonly StatSheet _stats;
    private readonly AbilityState _abilities;

    public IReadOnlyList<ActiveStatus> Statuses => _statuses;
    public bool BlocksMovement { get; private set; }
    public bool BlocksAttack { get; private set; }
    public bool Feared { get; private set; }
    public bool Charmed { get; private set; }
    public bool Frozen { get; private set; }
    public bool Linked { get; private set; }

    // Наибольший шанс среди активных Confusion (0 - нет замешательства)
    public float ConfusionChance { get; private set; }

    public StatusEffectSet(StatSheet stats, AbilityState abilities) {
        _stats = stats;
        _abilities = abilities;
    }

    public bool Has(StatusEffectType type) {
        for (var i = 0; i < _statuses.Count; i++) {
            if (_statuses[i].Spec.Type == type) return true;
        }

        return false;
    }

    public bool Has(ConfigId id) {
        for (var i = 0; i < _statuses.Count; i++) {
            if (_statuses[i].Spec.Id == id) return true;
        }

        return false;
    }

    public ActiveStatus Find(ConfigId id) {
        for (var i = 0; i < _statuses.Count; i++) {
            if (_statuses[i].Spec.Id == id) return _statuses[i];
        }

        return null;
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
            if (spec.IsPeriodicDamage) {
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

    /** Break: запоминает отключённую способность и пересобирает подавление. */
    public void SetBreakTarget(ActiveStatus active, UnitAbility ability, ConfigId abilityConfig) {
        active.BrokenAbility = ability;
        active.BrokenAbilityConfig = abilityConfig;
        Rebuild();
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
        Frozen = false;
        Linked = false;
        ConfusionChance = 0f;

        var suppressed = UnitAbility.None;
        _abilities.SuppressedConfigs.Clear();

        for (var i = 0; i < _statuses.Count; i++) {
            var active = _statuses[i];
            var spec = active.Spec;

            switch (spec.Type) {
                case StatusEffectType.Fear:
                    Feared = true;
                    break;
                case StatusEffectType.Charm:
                    Charmed = true;
                    break;
                case StatusEffectType.Frozen:
                    Frozen = true;
                    break;
                case StatusEffectType.Linked:
                    Linked = true;
                    break;
                case StatusEffectType.Confusion:
                    if (spec.Chance > ConfusionChance) ConfusionChance = spec.Chance;
                    break;
                case StatusEffectType.Break:
                    suppressed |= active.BrokenAbility;
                    if (active.BrokenAbilityConfig != default) {
                        _abilities.SuppressedConfigs.Add(active.BrokenAbilityConfig);
                    }

                    break;
            }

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

        _abilities.Suppressed = suppressed;
    }
}
