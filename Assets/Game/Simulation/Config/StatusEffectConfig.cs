using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Config/Status Effect Config")]
public sealed class StatusEffectConfig : ScriptableObject, EntityConfig {
    public ConfigId id { get; private set; }
    public StatusEffectType type;
    public int durationTicks = 60;
    public StackingRule stacking;
    [ShowIf("_stack")] public int maxStacks = 1;

    [Header("Damage over time")]
    [ShowIf("_damageOverTime")] public int periodTicks = 30;

    [ShowIf("_damageOverTime")] public int damagePerPeriod = 1;

    [Header("Stat modifier")]
    [ShowIf("_statModifier")] public StatType stat;

    [ShowIf("_statModifier")] public StatModifierMode modifierMode;
    [ShowIf("_statModifier")] public float modifierValue;

    [Header("Control")]
    [ShowIf("_control")] public StatusFlags flags;

    [ShowIf("_sleep")] public bool wakesOnDamage = true;

    [Header("Targeting")]
    [Tooltip("Кого может затронуть статус относительно команды источника")]
    public AffectSide side = AffectSide.Enemies;

    private bool _damageOverTime;
    private bool _statModifier;
    private bool _control;
    private bool _sleep;
    private bool _stack;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
        durationTicks = Mathf.Max(1, durationTicks);
        maxStacks = Mathf.Max(1, maxStacks);
        periodTicks = Mathf.Max(1, periodTicks);
        damagePerPeriod = Mathf.Max(0, damagePerPeriod);

        _damageOverTime = type == StatusEffectType.DamageOverTime;
        _statModifier = type == StatusEffectType.Slow;
        _control = type is StatusEffectType.Stun or StatusEffectType.Sleep or StatusEffectType.Fear;
        _sleep = type == StatusEffectType.Sleep;
        _stack = stacking == StackingRule.Stack;

        if (type == StatusEffectType.Fear) {
            flags = StatusFlags.BlockAttack;
        } else if (_control && flags == StatusFlags.None) {
            flags = StatusFlags.BlockMovement | StatusFlags.BlockAttack;
        } else if (!_control) {
            flags = StatusFlags.None;
        }
    }

    public StatusEffectSpec ToSpec(int durationOverrideTicks) {
        return new StatusEffectSpec {
            Id = id,
            Type = type,
            DurationTicks = durationOverrideTicks > 0 ? durationOverrideTicks : durationTicks,
            MaxStacks = maxStacks,
            Stacking = stacking,
            PeriodTicks = periodTicks,
            DamagePerPeriod = damagePerPeriod,
            Stat = stat,
            ModifierMode = modifierMode,
            ModifierValue = modifierValue,
            Flags = flags,
            WakesOnDamage = wakesOnDamage,
            Side = side,
        };
    }
}

[System.Serializable]
public struct StatusOnHit {
    [Expandable] public StatusEffectConfig status;

    [Tooltip("0 - использовать длительность из конфига статуса")]
    public int durationTicks;

    [Tooltip("Сколько попаданий должно пройти, чтобы наложить статус (1 - каждое попадание)")]
    public int hitsToProc;
}