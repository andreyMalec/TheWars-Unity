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

public enum TargetingMode {
    Nearest,
    Furthest,
    Fastest,
    Cluster,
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
    [ShowIf("_ranged")] public GameObject projectilePrefab;
    public StatusOnHit[] statusOnHit;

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

    [Header("Targeting")]
    public TargetingMode targetingMode = TargetingMode.Nearest;
    [Tooltip("Предпочитать юнитов базе")] public bool preferUnits = true;
    [ShowIf("_cluster")] public float clusterRadius = 3f;
    [ShowIf("_cluster")] public int clusterMinUnits = 2;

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
    private bool _cluster;

    private void OnValidate() {
        _ranged = attackType == UnitAttackType.Ranged;
        _shielded = (abilities & UnitAbility.Shielded) != 0;
        _evasive = (abilities & UnitAbility.Evasive) != 0;
        _invisible = (abilities & UnitAbility.Invisible) != 0;
        _parry = (abilities & UnitAbility.Parry) != 0;
        _flying = (abilities & UnitAbility.Flying) != 0;
        _cluster = targetingMode == TargetingMode.Cluster;
        id = ConfigId.ForObject(this);

        Debug.Log($"UnitConfig {name}[{id}] OnValidate; projectileId={projectileId}");
    }

    public Epoch _epoch => epoch;
    public EntityType _entityType => entityType;
}