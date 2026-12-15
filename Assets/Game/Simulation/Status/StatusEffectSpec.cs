using System;

public enum StatusEffectType {
    DamageOverTime,
    Slow,
    Stun,
    Sleep,
    Fear,
    Charm,
    Marked,
}

public enum StackingRule {
    Refresh,
    Stack,
    Ignore,
}

[Flags]
public enum StatusFlags {
    None = 0,
    BlockMovement = 1,
    BlockAttack = 2,
}

/**
 * Immutable snapshot of a status effect config, copied into the simulation when applied.
 * Everything the simulation needs to run a status lives here, config assets are not touched at runtime.
 */
public struct StatusEffectSpec {
    public ConfigId Id;
    public StatusEffectType Type;
    public int DurationTicks;
    public int MaxStacks;
    public StackingRule Stacking;
    public int PeriodTicks;
    public int DamagePerPeriod;
    public StatType Stat;
    public StatModifierMode ModifierMode;
    public float ModifierValue;
    public StatusFlags Flags;
    public bool WakesOnDamage;

    // Какие цели может затронуть эффект относительно команды источника
    public AffectSide Side;
}
