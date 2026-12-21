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
    [ShowIf("_damageOverTime")] [Tooltip("Bleed: период тикает только пока юнит движется")]
    public int periodTicks = 30;

    [ShowIf("_damageOverTime")] [Tooltip("Bleed: этот же урон наносится за каждую атаку")]
    public int damagePerPeriod = 1;

    [Header("Stat modifier")]
    [ShowIf("_statSelect")] public StatType stat;

    [ShowIf("_statSelect")] public StatModifierMode modifierMode;

    [ShowIf("_statModifier")] [Tooltip("Vulnerable: +доля входящего урона (0.25 = +25%)")]
    public float modifierValue;

    [Header("Control")]
    [ShowIf("_control")] public StatusFlags flags;

    [ShowIf("_sleep")] public bool wakesOnDamage = true;

    [Header("Confusion")]
    [ShowIf("_confusion")] [Range(0f, 1f)] [Tooltip("Шанс атаковать случайного врага вместо цели")]
    public float chance = 0.5f;

    [Header("Break")]
    [ShowIf("_break")] [Tooltip("Отключаемая способность; None - одна из способностей юнита (включая Ability Configs)")]
    public UnitAbility breakAbility;

    [Header("Burning")]
    [ShowIf("_burning")] [Tooltip("Радиус распространения на соседей, 0 - не распространяется")]
    public float spreadRadius = 1f;

    [ShowIf("_burning")] [Tooltip("Распространяется только на юнитов с этим тегом (например, Масло)")]
    public UnitTag spreadTag;

    [Header("Poisoned")]
    [ShowIf("_poisoned")] [Tooltip("Спелл на месте смерти (должен быть в ConfigDatabase)")]
    public SpellConfig deathSpell;

    [Header("Frozen")]
    [ShowIf("_frozen")] [Range(0f, 1f)] [Tooltip("Удар не меньше этой доли MaxHealth раскалывает лёд")]
    public float shatterThreshold = 0.1f;

    [ShowIf("_frozen")] [Tooltip("Доп. урон при раскалывании: доля от урона удара")]
    public float shatterBonus = 0.5f;

    [Header("Linked")]
    [ShowIf("_linked")] [Range(0f, 1f)] [Tooltip("Доля урона и лечения, передаваемая связанным юнитам")]
    public float linkShare = 0.5f;

    [Header("Targeting")]
    [Tooltip("Кого может затронуть статус относительно команды источника")]
    public AffectSide side = AffectSide.Enemies;

    private bool _damageOverTime;
    private bool _statModifier;
    private bool _statSelect;
    private bool _control;
    private bool _sleep;
    private bool _stack;
    private bool _confusion;
    private bool _break;
    private bool _burning;
    private bool _poisoned;
    private bool _frozen;
    private bool _linked;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
        durationTicks = Mathf.Max(1, durationTicks);
        maxStacks = Mathf.Max(1, maxStacks);
        periodTicks = Mathf.Max(1, periodTicks);
        damagePerPeriod = Mathf.Max(0, damagePerPeriod);
        spreadRadius = Mathf.Max(0f, spreadRadius);
        shatterBonus = Mathf.Max(0f, shatterBonus);

        _damageOverTime = type is StatusEffectType.DamageOverTime or StatusEffectType.Bleed
            or StatusEffectType.Burning or StatusEffectType.Poisoned;
        _statModifier = type is StatusEffectType.StatModifier or StatusEffectType.Vulnerable;
        _statSelect = type == StatusEffectType.StatModifier;
        _control = type is StatusEffectType.Stun or StatusEffectType.Sleep or StatusEffectType.Fear
            or StatusEffectType.Frozen;
        _sleep = type == StatusEffectType.Sleep;
        _stack = stacking == StackingRule.Stack;
        _confusion = type == StatusEffectType.Confusion;
        _break = type == StatusEffectType.Break;
        _burning = type == StatusEffectType.Burning;
        _poisoned = type == StatusEffectType.Poisoned;
        _frozen = type == StatusEffectType.Frozen;
        _linked = type == StatusEffectType.Linked;

        if (type == StatusEffectType.Vulnerable) {
            stat = StatType.DamageTaken;
            modifierMode = StatModifierMode.AdditivePercent;
        }

        if (type == StatusEffectType.Fear) {
            flags = StatusFlags.BlockAttack;
        } else if (type == StatusEffectType.Frozen && flags == StatusFlags.None) {
            flags = StatusFlags.BlockMovement;
        } else if (_control && flags == StatusFlags.None) {
            flags = StatusFlags.BlockMovement | StatusFlags.BlockAttack;
        } else if (!_control) {
            flags = StatusFlags.None;
        }
    }

    public StatusEffectSpec ToSpec(int durationOverrideTicks) {
        var isModifier = type is StatusEffectType.StatModifier or StatusEffectType.Vulnerable;

        return new StatusEffectSpec {
            Id = id,
            Name = name,
            Type = type,
            DurationTicks = durationOverrideTicks > 0 ? durationOverrideTicks : durationTicks,
            MaxStacks = maxStacks,
            Stacking = stacking,
            PeriodTicks = periodTicks,
            DamagePerPeriod = damagePerPeriod,
            Stat = type == StatusEffectType.Vulnerable ? StatType.DamageTaken : stat,
            ModifierMode = type == StatusEffectType.Vulnerable ? StatModifierMode.AdditivePercent : modifierMode,
            // Модификатор стата работает только у Stat Modifier / Vulnerable (у остальных поле скрыто)
            ModifierValue = isModifier ? modifierValue : 0f,
            Flags = flags,
            WakesOnDamage = wakesOnDamage,
            Chance = chance,
            BreakAbility = breakAbility,
            SpreadRadius = spreadRadius,
            SpreadTag = spreadTag,
            DeathSpellId = deathSpell != null ? deathSpell.id : default,
            ShatterThreshold = shatterThreshold,
            ShatterBonus = shatterBonus,
            LinkShare = linkShare,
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
