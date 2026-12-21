using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Config/Turret Config")]
public sealed class TurretConfig : ScriptableObject, EntityConfig, TypedEntity {
    public ConfigId id { get; private set; }
    [Tooltip("Название для интерфейса (пусто — имя ассета)")]
    public string displayName;
    [TextArea] public string description;
    public Epoch epoch;
    public EntityType entityType;
    [Tooltip("Цена в еде")]
    public int cost;
    [Tooltip("Дополнительная цена в ресурсах эпох (кремень, бронза...)")]
    public ResourceAmount[] extraCost;
    public float attackRange;
    public int damage;
    public bool rotateToTarget;

    public ProjectileConfig projectileConfig;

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
    [Baked] public AttackTicks[] attackTicks;

    [Baked] public ConfigId projectileId;
    [Baked] public Vector2[] projectilePositions;
    [Baked] public GameObject prefab;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
        var projId = ConfigId.ForObject(projectileConfig);
        projectileId = projId;
        Debug.Log($"TurretConfig {name}[{id}] OnValidate; projectileId={projectileId}");
    }

    public string Name => string.IsNullOrEmpty(displayName) ? name : displayName;

    public Epoch _epoch => epoch;
    public EntityType _entityType => entityType;
}