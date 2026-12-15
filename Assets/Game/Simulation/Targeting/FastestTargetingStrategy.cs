using UnityEngine;

[CreateAssetMenu(menuName = "Game/Targeting/Fastest")]
public sealed class FastestTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestSpeed = 0f;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            var speed = unit.Stats.Get(StatType.MoveSpeed);
            if (best != null && speed <= bestSpeed) continue;

            best = unit;
            bestSpeed = speed;
        }

        return best != null;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        // Скоростного юнита всегда предпочитаем базе
        return true;
    }
}
