using System;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public enum UnitAttackType {
    Melee,
    Ranged
}

public enum EntityType {
    Type1,
    Type2,
    Type3,
    Type4
}

[Flags]
public enum UnitAbility {
    None = 0,
    Shielded = 1,
    Evasive = 2,
    Invisible = 4,
    Tank = 8,
    Flying = 16,
    Parry = 32,
}

[CreateAssetMenu(menuName = "Game/Config/Unit Config")]
public sealed class UnitConfig : ScriptableObject, EntityConfig, TypedEntity {
    public ConfigId id { get; private set; }
    public Epoch epoch;
    public EntityType entityType;
    public UnitAttackType attackType;
    public int cost;
    public int maxHealth;
    public int spawnTicks;
    public float speed;
    public int damage;
    public float attackRangeMelee;
    [ShowIf("_ranged")] public float attackRangeRanged;
    [ShowIf("_ranged")] public bool canAttackWhileWalking;
    [ShowIf("_ranged")] public ProjectileConfig projectileConfig;
    public StatusOnHit[] statusOnHit;

    [Header("Tags")]
    [Tooltip("Теги юнита: Живое, Механическое, Нежить... Влияют на выбор цели и способности")]
    public UnitTag[] tags;

    [Header("Spells")]
    [Tooltip("Спеллы, порождаемые при попадании / по времени / по дистанции")]
    public SpellSpawnTrigger[] spellTriggers;

    [Header("Abilities")]
    [EnumFlags] public UnitAbility abilities;

    [ShowIf("_shielded")] public int shieldHits = 1;
    [ShowIf("_evasive")] public int evadeCharges = 1;
    [ShowIf("_invisible")] public float invisibleDuration = 5f;
    [ShowIf("_parry")] public float parryCooldown = 5f;
    [ShowIf("_parry")] public StatusEffectConfig parryEffect;
    [ShowIf("_flying")] public float flyingHeight = 1f;

    [Header("Ability Triggers")]
    [Expandable] [Tooltip("Способности по триггерам (стратегии): интервал, порог здоровья, дистанция, по попаданию")]
    public AbilityConfig[] abilityConfigs;

    [Header("Targeting")]
    [Tooltip("Стратегия выбора цели (SO). Если пусто - используется Nearest")]
    public TargetingStrategy targetingStrategy;

    [Header("Targeting Modifiers")]
    [Tooltip("Сначала выбирать цели с этими тегами, если они есть")]
    public UnitTag[] priorityTags;

    [Tooltip("Игнорировать цели с этими тегами")]
    public UnitTag[] excludedTags;

    [Tooltip("Фиксация: не менять цель, пока та не погибнет или не выйдет из радиуса")]
    public bool lockTarget;

    [Header("Baked")]
    [Baked] public Vector2[] collider;

    /**
     * 2 points - left bottom and right top
     */
    [Baked] public Vector2[] colliderBox;

    [Baked] public Vector2 movementCenter;

    [Baked] public UnitAttackTicks attackTicks;

    [Baked] public ConfigId projectileId;
    [Baked] [ShowIf("_ranged")] public Vector2 projectilePosition;
    [Baked] public GameObject prefab;

    private bool _ranged;
    private bool _shielded;
    private bool _evasive;
    private bool _invisible;
    private bool _parry;
    private bool _flying;

    private void OnValidate() {
        _ranged = attackType == UnitAttackType.Ranged;
        _shielded = (abilities & UnitAbility.Shielded) != 0;
        _evasive = (abilities & UnitAbility.Evasive) != 0;
        _invisible = (abilities & UnitAbility.Invisible) != 0;
        _parry = (abilities & UnitAbility.Parry) != 0;
        _flying = (abilities & UnitAbility.Flying) != 0;
        id = ConfigId.ForObject(this);

        if (_ranged) {
            var projId = ConfigId.ForObject(projectileConfig);
            projectileId = projId;
        } else {
            projectileId = default;
        }

        Debug.Log($"UnitConfig {name}[{id}] OnValidate; projectileId={projectileId}");
    }

    public Epoch _epoch => epoch;
    public EntityType _entityType => entityType;
}