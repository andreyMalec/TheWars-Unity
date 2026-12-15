using UnityEngine;

/**
 * Самый сильный - противник с наибольшим максимальным HP.
 */
[CreateAssetMenu(menuName = "Game/Targeting/Strongest")]
public sealed class StrongestTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestMaxHealth = int.MinValue;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            if (best != null && unit.MaxHealth <= bestMaxHealth) continue;

            best = unit;
            bestMaxHealth = unit.MaxHealth;
        }

        return best != null;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return true;
    }
}
