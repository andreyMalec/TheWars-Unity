using UnityEngine;

/**
 * Цель с определённым тегом - ближайший противник, у которого есть заданный тег
 * (например, только механические или только живые).
 */
[CreateAssetMenu(menuName = "Game/Targeting/With Tag")]
public sealed class TagTargetingStrategy : TargetingStrategy {
    [Tooltip("Искать цели только с этим тегом")]
    public UnitTag requiredTag;

    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        if (requiredTag == null) return false;

        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;
            if (!unit.Tags.Has(requiredTag)) continue;

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = unit;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return true;
    }
}
