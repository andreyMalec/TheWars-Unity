using UnityEngine;

/**
 * Самый опасный - противник с наибольшим уроном в секунду.
 * DPS считается по damage конфига и полному циклу атаки (Execute + Recovery тики).
 */
[CreateAssetMenu(menuName = "Game/Targeting/Most Dangerous")]
public sealed class MostDangerousTargetingStrategy : TargetingStrategy {
    protected override bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, bool requirePriorityTag, out UnitState best
    ) {
        best = null;
        var bestDps = -1f;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsTargetable(fr, unit, team, ctx, requirePriorityTag)) continue;

            var dps = Dps(fr, unit);
            if (best != null && dps <= bestDps) continue;

            best = unit;
            bestDps = dps;
        }

        return best != null;
    }

    private static float Dps(Frame fr, UnitState unit) {
        var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
        if (config == null) return 0f;

        // Учитываем модификаторы урона и скорости атаки (статусы, Легионер...)
        var damage = unit.Stats.Get(StatType.Damage);
        var cycleTicks = AttackCycleTicks(config);
        return cycleTicks <= 0
            ? damage
            : damage * unit.Stats.Get(StatType.AttackSpeed) * Simulation.TickRate / cycleTicks;
    }

    private static int AttackCycleTicks(UnitConfig config) {
        var ticks = config.attackType == UnitAttackType.Ranged
            ? config.attackTicks.standingRanged
            : config.attackTicks.standingMelee;

        if (ticks == null || ticks.Length == 0) return 0;

        var total = 0;
        for (var i = 0; i < ticks.Length; i++) {
            total += Mathf.Max(0, ticks[i].value);
        }

        return total;
    }
}
