using System;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class SpellConfigBaker : MonoBehaviour {
    [SerializeField] [Expandable] private SpellConfig spellConfig;

    private void OnValidate() {
        if (spellConfig == null) return;

        BakerUtility.BakePrefabReference(spellConfig, gameObject, ref spellConfig.prefab);
    }

    [Button]
    private void BakeConfigs() {
        var collider = GetComponent<CircleCollider2D>();
        BakerUtility.Begin("Bake Spell Config", spellConfig, collider);
        if (collider != null) {
            spellConfig.radius = collider.radius;
            collider.enabled = false;
        }

        BakerUtility.Save(spellConfig, collider);
    }
}
