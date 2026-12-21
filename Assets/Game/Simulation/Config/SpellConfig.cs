using System;
using NaughtyAttributes;
using UnityEngine;

public enum SpellMovementMode {
    /// <summary>Stays where it was spawned.</summary>
    Stationary,

    /// <summary>Keeps the offset from its caster and follows them while they live.</summary>
    FollowCaster,

    /// <summary>Follows its target.</summary>
    FollowTarget,

    /// <summary>Moves in its own direction at its own speed.</summary>
    Independent,
}

public enum SpellTriggerType {
    /// <summary>Fires when the owner lands a hit (unit melee hit or projectile hit).</summary>
    OnHit,

    /// <summary>Fires every <see cref="SpellSpawnTrigger.interval"/> seconds.</summary>
    EverySeconds,

    /// <summary>Fires every <see cref="SpellSpawnTrigger.interval"/> meters travelled.</summary>
    EveryMeters,
}

[Serializable]
public struct SpellSpawnTrigger {
    public SpellConfig spell;
    public SpellTriggerType type;

    [Tooltip("EverySeconds - seconds between spawns; EveryMeters - meters between spawns; OnHit - ignored")]
    public float interval;
}

[CreateAssetMenu(menuName = "Game/Config/Spell Config")]
public sealed class SpellConfig : ScriptableObject, EntityConfig {
    public ConfigId id { get; private set; }

    [Header("Lifetime")]
    [Tooltip("0 - бесконечное время жизни")]
    public float duration = 3f;

    [Header("Movement")]
    public SpellMovementMode movement = SpellMovementMode.Stationary;

    [ShowIf("_independent")] [Tooltip("Направление движения; ноль - направление источника")]
    public Vector2 direction = Vector2.right;

    [ShowIf("_independent")] public float speed;

    [ShowIf("_independent")] [Tooltip("Зеркалить направление для правой команды")]
    public bool mirrorDirectionForTeam = true;

    [Header("Size")]
    public float radius = 1f;

    [Tooltip("Масштаб относительно времени жизни (0..1)")]
    public AnimationCurve scaleCurve = AnimationCurve.Constant(0f, 1f, 1f);

    [Header("Damage over time")]
    [Tooltip("Урон всем подходящим целям в радиусе за период; 0 - отключено")]
    public int damagePerPeriod;

    [ShowIf("_damageOverTime")] public float damagePeriodSeconds = 0.5f;

    [ShowIf("_damageOverTime")] public AffectSide damageSide = AffectSide.Enemies;

    [Header("Heal over time")]
    [Tooltip("Лечение всем подходящим юнитам в радиусе за период; 0 - отключено")]
    public int healPerPeriod;
    [ShowIf("_healOverTime")] public float healPeriodSeconds = 1f;
    [ShowIf("_healOverTime")] public AffectSide healSide = AffectSide.Allies;

    [Header("Explosion")]
    public bool explodeOnExpire;

    [ShowIf("_explode")] public int explosionDamage;

    [ShowIf("_explode")] [Tooltip("0 - использовать основной радиус")]
    public float explosionRadius;

    [ShowIf("_explode")] public AffectSide explosionSide = AffectSide.Enemies;

    [ShowIf("_explode")] public StatusOnHit[] explosionStatuses;

    [Header("Statuses")]
    [Tooltip("Статусы, накладываемые один раз при появлении")]
    public StatusOnHit[] statusOnStart;

    [Tooltip("Статусы, накладываемые периодически")]
    public StatusOnHit[] statusPerPeriod;

    [ShowIf("_periodicStatuses")] public float statusPeriodSeconds = 0.5f;

    [Header("Blocking")]
    [Tooltip("Блокирует движение юнитов (по умолчанию - нет)")]
    public bool blockMovement;

    [Header("Baked")]
    [Baked] public GameObject prefab;

    [Baked] public GameObject explosionPrefab;

    private bool _independent;
    private bool _damageOverTime;
    private bool _healOverTime;
    private bool _explode;
    private bool _periodicStatuses;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
        duration = Mathf.Max(0f, duration);
        radius = Mathf.Max(0f, radius);
        speed = Mathf.Max(0f, speed);
        damagePerPeriod = Mathf.Max(0, damagePerPeriod);
        damagePeriodSeconds = Mathf.Max(0f, damagePeriodSeconds);
        explosionDamage = Mathf.Max(0, explosionDamage);
        explosionRadius = Mathf.Max(0f, explosionRadius);
        statusPeriodSeconds = Mathf.Max(0f, statusPeriodSeconds);

        _independent = movement == SpellMovementMode.Independent;
        _damageOverTime = damagePerPeriod > 0;
        healPerPeriod = Mathf.Max(0, healPerPeriod);
        healPeriodSeconds = Mathf.Max(0f, healPeriodSeconds);
        _healOverTime = healPerPeriod > 0;
        _explode = explodeOnExpire;
        _periodicStatuses = statusPerPeriod != null && statusPerPeriod.Length > 0;

        if (scaleCurve == null) {
            scaleCurve = AnimationCurve.Constant(0f, 1f, 1f);
        }
    }
}