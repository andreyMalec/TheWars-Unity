using System;
using System.Linq;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class BaseConfigBaker : MonoBehaviour {
    [Expandable] [SerializeField] private BaseConfig baseConfig;

    private void OnValidate() {
        if (baseConfig == null) return;

        var thisPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);
        if (string.IsNullOrEmpty(thisPrefab)) return;
        baseConfig.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(thisPrefab);

        Debug.Log($"[BaseConfigBaker] Baked base config for {thisPrefab}");
    }

    [Button]
    private void BakeConfigs() {
        var view = GetComponent<BaseView>();
        baseConfig.slotPositions = view.slots.Select(t => new Vector2(t.localPosition.x, t.localPosition.z)).ToArray();
        var collider = GetComponent<BoxCollider2D>();
        baseConfig.colliderOffset = collider.offset;
        baseConfig.colliderSize = collider.size;
        collider.enabled = false;
    }

    private void OnDrawGizmos() {
        if (baseConfig == null) return;

        // Слоты турелей — в плоскости спрайта базы
        if (baseConfig.slotPositions != null) {
            Gizmos.color = Color.greenYellow;
            for (int i = 0; i < baseConfig.slotPositions.Length; i++) {
                var slot = baseConfig.slotPositions[i];
                Gizmos.DrawWireSphere(GizmoUtility.SpritePoint(transform, new Vector3(slot.x, 0f, slot.y)), 0.5f);
            }
        }

        // Коллайдер базы — прямоугольник на земле (см. BaseBoundsUtility) и радиус базы
        var ground = GizmoUtility.GroundUnder(transform);
        var origin = new Vector2(ground.x, ground.z);
        var center = origin + baseConfig.colliderOffset;
        var half = baseConfig.colliderSize * 0.5f;
        Gizmos.color = Color.white;
        GizmoUtility.GroundRect(center - half, center + half);
        Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
        GizmoUtility.FlatCircle(ground, BaseBoundsUtility.GetRadius(baseConfig));
    }
}