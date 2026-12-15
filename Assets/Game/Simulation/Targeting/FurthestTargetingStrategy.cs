using UnityEngine;

[CreateAssetMenu(menuName = "Game/Targeting/Furthest")]
public sealed class FurthestTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestDistanceSqr = -1f;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            if (distanceSqr <= bestDistanceSqr) continue;

            best = unit;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return unitDistanceSqr >= baseDistanceSqr;
    }
}
