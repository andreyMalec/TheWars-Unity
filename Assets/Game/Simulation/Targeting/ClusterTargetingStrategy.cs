using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Targeting/Cluster")]
public sealed class ClusterTargetingStrategy : TargetingStrategy {
    [Tooltip("Радиус кластера")]
    [MinValue(0.01f)] public float clusterRadius = 3f;

    [Tooltip("Минимальное количество юнитов в кластере")]
    [MinValue(1)] public int clusterMinUnits = 2;

    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestCount = 0;
        var bestDistanceSqr = float.MaxValue;
        var radiusSqr = clusterRadius * clusterRadius;

        foreach (var centerPair in fr.Units) {
            var center = centerPair.Value;
            if (!IsTargetable(fr, center, team, ctx, requirePriorityTag)) continue;

            var count = 0;
            foreach (var otherPair in fr.Units) {
                var other = otherPair.Value;
                if (!IsTargetable(fr, other, team, ctx, requirePriorityTag)) continue;
                if ((other.Position - center.Position).sqrMagnitude <= radiusSqr) {
                    count++;
                }
            }

            if (count < clusterMinUnits) continue;

            var distanceSqr = (center.Position - origin).sqrMagnitude;
            if (best != null && (count < bestCount || (count == bestCount && distanceSqr >= bestDistanceSqr))) {
                continue;
            }

            best = center;
            bestCount = count;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        // Кластер всегда предпочтительнее базы
        return true;
    }
}
