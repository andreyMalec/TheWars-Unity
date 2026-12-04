using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Config/Turret Config")]
public sealed class TurretConfig : ScriptableObject, EntityConfig, TypedEntity {
    public ConfigId id { get; private set; }
    public Epoch epoch;
    public EntityType entityType;
    public int cost;
    public float attackRange;
    public int damage;
    public bool rotateToTarget;

    [Header("Targeting")]
    public TargetingMode targetingMode = TargetingMode.Nearest;

    [Tooltip("Предпочитать юнитов базе")] public bool preferUnits = true;
    [ShowIf("_cluster")] public float clusterRadius = 3f;
    [ShowIf("_cluster")] public int clusterMinUnits = 2;

    [Header("Baked")]
    [Baked] public AttackTicks[] attackTicks;

    [Baked] public GameObject projectilePrefab;

    [Baked] public ConfigId projectileId;
    [Baked] public Vector2[] projectilePositions;
    [Baked] public GameObject prefab;

    private bool _cluster;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
        _cluster = targetingMode == TargetingMode.Cluster;
        Debug.Log($"TurretConfig {name}[{id}] OnValidate; projectileId={projectileId}");
    }

    public Epoch _epoch => epoch;
    public EntityType _entityType => entityType;
}