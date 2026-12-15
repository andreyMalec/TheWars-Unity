using UnityEngine;

[CreateAssetMenu(menuName = "Game/Targeting/Nearest")]
public sealed class NearestTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, out UnitState best
    ) {
        best = null;
        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx)) continue;

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = unit;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }
}
