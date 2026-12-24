using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public class UnitConfigBaker : MonoBehaviour {
    [SerializeField] private UnitConfig unitConfig;
    [SerializeField] [ShowIf("_ranged")] private Transform projectilePosition;

    private bool _ranged;

    private void OnValidate() {
        _ranged = unitConfig?.attackType == UnitAttackType.Ranged;
        if (unitConfig == null) return;

        BakerUtility.BakePrefabReference(unitConfig, gameObject, ref unitConfig.prefab);
        // projectileId не сериализуется (readonly ConfigId) — просто пересчитываем
        if (_ranged) unitConfig.projectileId = ConfigId.ForObject(unitConfig.projectileConfig);
    }

    [Button]
    private void BakeConfigs() {
        var collider = GetComponent<PolygonCollider2D>();
        BakerUtility.Begin("Bake Unit Config", unitConfig, collider);
        var points = collider.points;
        unitConfig.collider = points;
        unitConfig.colliderBox = new Vector2[2];
        var sortedX = points.OrderBy(point => point.x).ToList();
        var sortedY = points.OrderBy(point => point.y).ToList();
        unitConfig.colliderBox[0] = new Vector2(sortedX.First().x, sortedY.First().y);
        unitConfig.colliderBox[1] = new Vector2(sortedX.Last().x, sortedY.Last().y);
        collider.enabled = false;

        unitConfig.projectilePosition = _ranged ? projectilePosition.localPosition : Vector2.zero;

        var animator = GetComponent<UnitAnimator>();
        // Свои тайминги атак: клипы пересоздаются по меткам и подставляются в animationConfig
        AttackClipRetimer.Apply(animator);
        unitConfig.attackTicks.standingMelee = animator.animationConfig.StandingMeleeAttack.AttackTicks();
        unitConfig.attackTicks.standingRanged = animator.animationConfig.StandingRangedAttack.AttackTicks();
        unitConfig.attackTicks.walkingRanged = animator.animationConfig.WalkingRangedAttack.AttackTicks();

        var renderer = GetComponentInChildren<SpriteRenderer>();
        unitConfig.movementCenter = renderer.sprite.pivot / renderer.sprite.pixelsPerUnit * 0.8f;

        BakerUtility.Save(unitConfig, collider, animator);
    }

    private void OnDrawGizmos() {
        if (unitConfig == null) return;

        // Дальности атаки и радиус юнита — круги на земле (см. Frame.IsInRange, MovementSystem)
        var ground = GizmoUtility.GroundUnder(transform);
        Gizmos.color = Color.lightSkyBlue;
        GizmoUtility.FlatCircle(ground, unitConfig.attackRangeMelee);

        if (unitConfig.attackType == UnitAttackType.Ranged) {
            Gizmos.color = Color.deepSkyBlue;
            GizmoUtility.FlatCircle(ground, unitConfig.attackRangeRanged);
        }

        Gizmos.color = Color.darkGoldenRod;
        GizmoUtility.FlatCircle(ground, unitConfig.movementCenter.x);

        // Коллайдер и точка вылета снаряда — в плоскости спрайта
        if (unitConfig.collider != null && unitConfig.collider.Length > 0) {
            Gizmos.color = Color.red;
            GizmoUtility.SpritePolygon(transform, unitConfig.collider);
        }

        if (unitConfig.colliderBox != null && unitConfig.colliderBox.Length == 2) {
            Gizmos.color = new Color(1f, 0f, 0f, .25f);
            var p0 = unitConfig.colliderBox[0];
            var p1 = unitConfig.colliderBox[1];
            GizmoUtility.SpriteRect(transform, Vector2.Min(p0, p1), Vector2.Max(p0, p1));
        }

        if (unitConfig.attackType == UnitAttackType.Ranged) {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(GizmoUtility.SpritePoint(transform, unitConfig.projectilePosition), 0.15f);
        }
    }
}