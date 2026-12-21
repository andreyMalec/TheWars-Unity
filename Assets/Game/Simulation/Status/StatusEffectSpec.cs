using System;
using UnityEngine;

// Новые значения добавляются только в конец: ассеты хранят тип статуса числом
public enum StatusEffectType {
    DamageOverTime,
    // Стат модификатор (раньше Slow): изменяет выбранный стат
    [InspectorName("Stat Modifier")] StatModifier,
    Stun,
    Sleep,
    Fear,
    Charm,
    Marked,
    // Может атаковать случайного врага в радиусе атаки вместо своей цели
    Confusion,
    // Отключает одну из способностей
    Break,
    // Получает больше урона от всех источников (стат DamageTaken)
    Vulnerable,
    // Урон при передвижении или атаке
    Bleed,
    // Периодический урон, распространяется на соседей с тегом
    Burning,
    // Периодический урон, при смерти оставляет ядовитую область
    Poisoned,
    // Блокирует движение, сильный удар раскалывает лёд с доп. уроном
    Frozen,
    // Часть урона и лечения передаётся другим связанным юнитам
    Linked,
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
    // Имя ассета (для логов)
    public string Name;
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

    // Confusion: шанс атаковать случайного врага
    public float Chance;

    // Break: какая способность отключается (None - одна из имеющихся у юнита)
    public UnitAbility BreakAbility;

    // Burning: распространение на соседей с тегом
    public float SpreadRadius;
    public UnitTag SpreadTag;

    // Poisoned: спелл (ядовитая область), появляющийся на месте смерти
    public ConfigId DeathSpellId;

    // Frozen: удар не меньше доли MaxHealth раскалывает лёд и наносит доп. урон (доля от удара)
    public float ShatterThreshold;
    public float ShatterBonus;

    // Linked: доля урона/лечения, передаваемая связанным юнитам
    public float LinkShare;

    // Какие цели может затронуть эффект относительно команды источника
    public AffectSide Side;

    /** Тип наносит периодический урон (DOT, Кровотечение, Горение, Отравление). */
    public bool IsPeriodicDamage =>
        Type is StatusEffectType.DamageOverTime or StatusEffectType.Bleed or StatusEffectType.Burning
            or StatusEffectType.Poisoned;

    /** Отрицательный эффект (снимается Крепким панцирем): всё, что не накладывается только на союзников. */
    public bool IsNegative => Side != AffectSide.Allies;
}
