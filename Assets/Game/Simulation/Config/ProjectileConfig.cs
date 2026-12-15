using System;
using NaughtyAttributes;
using UnityEngine;

public enum ProjectileType {
    Linear,
    Homing,
    Ballistic
}

[CreateAssetMenu(menuName = "Game/Config/Projectile Config")]
public sealed class ProjectileConfig : ScriptableObject, EntityConfig {
    public ConfigId id { get; private set; }
    public float speed;
    public ProjectileType type;
    [ShowIf("_ballistic")] public float gravity;
    [ShowIf("_ballistic")] public bool highArc;
    [ShowIf("_ballistic")] public bool autoSwitchArcRoot;
    public StatusOnHit[] statusOnHit;

    [Header("Piercing")]
    [Tooltip("0 - снаряд пробивает только цель, 1+ - количество дополнительных целей")] public int pierceCount;

    [Tooltip("Доля урона, остающаяся после каждого пробития (1 - без потерь, 0.5 - половина)")]
    [Range(0f, 1f)] public float pierceDamageMultiplier = 1f;

    [Header("Boomerang")]
    [Tooltip("0 - отключено; иначе дистанция, после которой снаряд возвращается к источнику")]
    public float boomerangDistance;

    [Header("Spells")]
    [Tooltip("Спеллы, порождаемые при попадании / по времени / по дистанции")]
    public SpellSpawnTrigger[] spellTriggers;

    [Header("Baked")]
    [Baked] public float radius;

    [Baked] public GameObject prefab;

    private bool _ballistic;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
        speed = Mathf.Max(0, speed);
        radius = Mathf.Max(0, radius);

        _ballistic = type == ProjectileType.Ballistic;
        pierceCount = Mathf.Max(0, pierceCount);
        pierceDamageMultiplier = Mathf.Clamp01(pierceDamageMultiplier);
        boomerangDistance = Mathf.Max(0f, boomerangDistance);

        Debug.Log($"ProjectileConfig {name}[{id}] OnValidate");
    }
}