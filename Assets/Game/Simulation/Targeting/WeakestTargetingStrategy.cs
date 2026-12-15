using UnityEngine;

/**
 * Самый слабый - противник с наименьшим текущим HP.
 */
[CreateAssetMenu(menuName = "Game/Targeting/Weakest")]
public sealed class WeakestTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestHealth = int.MaxValue;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            if (best != null && unit.Health >= bestHealth) continue;

            best = unit;
            bestHealth = unit.Health;
        }

        return best != null;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return true;
    }
}
