using System;
using System.Linq;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class ProjectileConfigBaker : MonoBehaviour {
    [SerializeField] public ProjectileConfig projectileConfig;

    private void OnValidate() {
        if (projectileConfig == null) return;

        BakerUtility.BakePrefabReference(projectileConfig, gameObject, ref projectileConfig.prefab);
    }

    [Button]
    private void BakeConfigs() {
        var collider = GetComponent<CircleCollider2D>();
        BakerUtility.Begin("Bake Projectile Config", projectileConfig, collider);
        projectileConfig.radius = collider.radius;
        collider.enabled = false;
        BakerUtility.Save(projectileConfig, collider);
    }

    private void OnDrawGizmos() {
        if (projectileConfig == null) return;

        // Попадание считается по кругу в плоскости земли на высоте снаряда (см. DamageSystem)
        Gizmos.color = Color.green;
        GizmoUtility.FlatCircle(transform.position, projectileConfig.radius);
    }
}