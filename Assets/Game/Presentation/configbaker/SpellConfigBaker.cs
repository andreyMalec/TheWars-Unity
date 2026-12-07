using System;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class SpellConfigBaker : MonoBehaviour {
    [SerializeField] [Expandable] private SpellConfig spellConfig;

    private void OnValidate() {
        if (spellConfig == null) return;

        var thisPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);
        if (string.IsNullOrEmpty(thisPrefab)) return;
        spellConfig.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(thisPrefab);

        Debug.Log($"[SpellConfigBaker] Baked spell config for {thisPrefab}");
    }

    [Button]
    private void BakeConfigs() {
        var collider = GetComponent<CircleCollider2D>();
        if (collider != null) {
            spellConfig.radius = collider.radius;
            collider.enabled = false;
        }
    }
}
