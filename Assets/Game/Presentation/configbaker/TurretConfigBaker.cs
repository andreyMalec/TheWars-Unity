using System;
using System.Linq;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class TurretConfigBaker : MonoBehaviour {
    [SerializeField] private TurretConfig turretConfig;
    [SerializeField] private Transform[] projectilePosition;

    private void OnValidate() {
        if (turretConfig == null) return;

        var thisPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);
        if (string.IsNullOrEmpty(thisPrefab)) return;
        turretConfig.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(thisPrefab);

        var projId = ConfigId.ForObject(turretConfig.projectileConfig);
        turretConfig.projectileId = projId;

        Debug.Log($"[TurretConfigBaker] Baked turret config for {thisPrefab}");
    }

    [Button]
    private void BakeConfigs() {
        turretConfig.projectilePositions = projectilePosition.Select(p => p.localPosition.ToVector2()).ToArray();
        var view = GetComponent<TurretView>();
        view.turretConfig = turretConfig;

        turretConfig.attackTicks = view.fireAnimation.AttackTicks();
    }

    private void OnDrawGizmos() {
        if (turretConfig == null) return;

        // Дальность атаки — круг на земле под турелью
        Gizmos.color = Color.deepSkyBlue;
        GizmoUtility.FlatCircle(GizmoUtility.GroundUnder(transform), turretConfig.attackRange);

        // Точки вылета снарядов — в плоскости спрайта
        if (turretConfig.projectilePositions == null) return;
        Gizmos.color = Color.yellow;
        for (var i = 0; i < turretConfig.projectilePositions.Length; i++) {
            Gizmos.DrawWireSphere(GizmoUtility.SpritePoint(transform, turretConfig.projectilePositions[i]), 0.15f);
        }
    }
}