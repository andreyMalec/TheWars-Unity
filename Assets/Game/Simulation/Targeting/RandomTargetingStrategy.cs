using UnityEngine;

/**
 * Случайный противник. Выбор детерминированный (тик + id юнита),
 * цель стабильна в пределах окна RandomWindowTicks.
 */
[CreateAssetMenu(menuName = "Game/Targeting/Random")]
public sealed class RandomTargetingStrategy : TargetingStrategy {
    private const int RandomWindowTicks = Simulation.TickRate / 2;

    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;

        var count = 0;
        foreach (var pair in fr.Units) {
            if (IsTargetable(fr, pair.Value, team, ctx, requirePriorityTag)) count++;
        }

        if (count == 0) return false;

        var window = fr.Tick / RandomWindowTicks;
        var index = (int)(Hash(window, ctx.SelfEntityId) % (uint)count);

        var i = 0;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            if (i == index) {
                best = unit;
                return true;
            }

            i++;
        }

        return false;
    }

    protected override bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return true;
    }

    private static uint Hash(int window, int selfEntityId) {
        unchecked {
            var h = (uint)(selfEntityId * 73856093) ^ (uint)(window * 19349663);
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return h;
        }
    }
}
