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

        var thisPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);
        if (string.IsNullOrEmpty(thisPrefab)) return;
        unitConfig.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(thisPrefab);

        if (_ranged) {
            var d = unitConfig.projectilePrefab.GetComponent<ProjectileConfigBaker>();
            var projId = ConfigId.ForObject(d.projectileConfig);
            unitConfig.projectileId = projId;
        }

        Debug.Log($"[UnitConfigBaker] Baked unit config for {thisPrefab}");
    }

    [Button]
    private void BakeConfigs() {
        var collider = GetComponent<PolygonCollider2D>();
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
        unitConfig.attackTicks.standingMelee = animator.animationConfig.StandingMeleeAttack.AttackTicks();
        unitConfig.attackTicks.standingRanged = animator.animationConfig.StandingRangedAttack.AttackTicks();
        unitConfig.attackTicks.walkingRanged = animator.animationConfig.WalkingRangedAttack.AttackTicks();

        var renderer = GetComponentInChildren<SpriteRenderer>();
        unitConfig.movementCenter = renderer.sprite.pivot / renderer.sprite.pixelsPerUnit * 0.8f;
    }

    private void OnDrawGizmos() {
        if (unitConfig == null) return;
        if (unitConfig.collider.Length == 0) return;
        var mirrored = transform.localScale.x < 0f;
        var origin = (Vector2)transform.position;
        var facingSign = mirrored ? -1f : 1f;

        UnitColliderUtility.GetWorldColliderBox(unitConfig.colliderBox, origin, mirrored, out var boxMin, out var boxMax);

        // Melee attack box: anchored at the origin, extending attackRangeMelee in the facing direction,
        // with the collider's vertical extent. Mirrors UnitWeaponSystem.
        var meleeFar = origin.x + unitConfig.attackRangeMelee * facingSign;
        DrawBox(new Vector2(Mathf.Min(origin.x, meleeFar), boxMin.y),
            new Vector2(Mathf.Max(origin.x, meleeFar), boxMax.y), Color.lightSkyBlue);

        if (unitConfig.attackType == UnitAttackType.Ranged) {
            var projectileStart = UnitColliderUtility.ToWorldPoint(unitConfig.projectilePosition, origin, mirrored);
            var rangedFar = projectileStart.x + unitConfig.attackRangeRanged * facingSign;
            DrawBox(new Vector2(Mathf.Min(projectileStart.x, rangedFar), boxMin.y),
                new Vector2(Mathf.Max(projectileStart.x, rangedFar), boxMax.y), Color.deepSkyBlue);
        }

        Gizmos.color = Color.darkGoldenRod;
        Gizmos.DrawWireSphere(new Vector3(origin.x, origin.y - unitConfig.movementCenter.y, 0f),
            unitConfig.movementCenter.x);

        Gizmos.color = Color.red;
        for (int i = 0; i < unitConfig.collider.Length - 1; i++) {
            var point1 = UnitColliderUtility.ToWorldPoint(unitConfig.collider[i], origin, mirrored);
            var point2 = UnitColliderUtility.ToWorldPoint(unitConfig.collider[i + 1], origin, mirrored);
            Gizmos.DrawLine(new Vector3(point1.x, point1.y, 0f), new Vector3(point2.x, point2.y, 0f));
        }

        var lastPoint =
            UnitColliderUtility.ToWorldPoint(unitConfig.collider[unitConfig.collider.Length - 1], origin, mirrored);
        var firstPoint = UnitColliderUtility.ToWorldPoint(unitConfig.collider[0], origin, mirrored);
        Gizmos.DrawLine(
            new Vector3(lastPoint.x, lastPoint.y, 0f),
            new Vector3(firstPoint.x, firstPoint.y, 0f));

        DrawBox(boxMin, boxMax, new Color(1f, 0.0f, 0.0f, .25f));
    }

    private static void DrawBox(Vector2 min, Vector2 max, Color color) {
        Gizmos.color = color;
        var a = new Vector3(min.x, min.y, 0f);
        var b = new Vector3(min.x, max.y, 0f);
        var c = new Vector3(max.x, max.y, 0f);
        var d = new Vector3(max.x, min.y, 0f);
        Gizmos.DrawLine(a, b);
        Gizmos.DrawLine(b, c);
        Gizmos.DrawLine(c, d);
        Gizmos.DrawLine(d, a);
    }
}