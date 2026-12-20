using System;
using System.Linq;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class ProjectileConfigBaker : MonoBehaviour {
    [SerializeField] public ProjectileConfig projectileConfig;

    private void OnValidate() {
        if (projectileConfig == null) return;

        var thisPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);
        if (string.IsNullOrEmpty(thisPrefab)) return;
        Debug.Log($"[ProjectileConfigBaker] Baked projectile config for {thisPrefab}");
        projectileConfig.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(thisPrefab);
    }

    [Button]
    private void BakeConfigs() {
        var collider = GetComponent<CircleCollider2D>();
        projectileConfig.radius = collider.radius;
        collider.enabled = false;
    }

    private void OnDrawGizmos() {
        if (projectileConfig == null) return;

        // Попадание считается по кругу в плоскости земли на высоте снаряда (см. DamageSystem)
        Gizmos.color = Color.green;
        GizmoUtility.FlatCircle(transform.position, projectileConfig.radius);
    }
}