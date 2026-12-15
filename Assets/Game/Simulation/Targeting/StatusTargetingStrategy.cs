using UnityEngine;

/**
 * Цель с эффектом - ближайший противник, на котором висит выбранный статус.
 * Для правила "С меткой" используется статус Marked.
 */
[CreateAssetMenu(menuName = "Game/Targeting/With Status")]
public sealed class StatusTargetingStrategy : TargetingStrategy {
    [Tooltip("Искать цели с этим статусом (например, Marked)")]
    public StatusEffectType status = StatusEffectType.Marked;

    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;
            if (!unit.Statuses.Has(status)) continue;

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
