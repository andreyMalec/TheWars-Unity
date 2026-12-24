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

        BakerUtility.BakePrefabReference(turretConfig, gameObject, ref turretConfig.prefab);
        // projectileId не сериализуется (readonly ConfigId) — просто пересчитываем
        turretConfig.projectileId = ConfigId.ForObject(turretConfig.projectileConfig);
    }

    [Button]
    private void BakeConfigs() {
        var view = GetComponent<TurretView>();
        BakerUtility.Begin("Bake Turret Config", turretConfig, view);
        turretConfig.projectilePositions = projectilePosition.Select(p => p.localPosition.ToVector2()).ToArray();
        view.turretConfig = turretConfig;
        turretConfig.attackTicks = view.fireAnimation.AttackTicks();
        BakerUtility.Save(turretConfig, view);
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