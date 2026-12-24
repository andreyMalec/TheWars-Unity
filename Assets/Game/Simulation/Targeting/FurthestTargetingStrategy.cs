using UnityEngine;

/** Цель — враг дальше всех от своей базы (задняя линия противника): для фланкеров. */
[CreateAssetMenu(menuName = "Game/Targeting/Furthest")]
public sealed class FurthestTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestDistanceSqr = -1f;
        // Дальность считаем от своей базы, а не от юнита: иначе по мере движения "самой дальней"
        // становится то одна, то другая цель и юнит мечется, не доходя ни до одной.
        // Самый дальний от своей базы враг — задняя линия противника.
        if (fr.TryFindBaseByTeam(team, out var ownBase)) origin = ownBase.Position.Flat;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            var distanceSqr = unit.Position.FlatSqrDistanceTo(origin);
            if (distanceSqr <= bestDistanceSqr) continue;

            best = unit;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }
}
