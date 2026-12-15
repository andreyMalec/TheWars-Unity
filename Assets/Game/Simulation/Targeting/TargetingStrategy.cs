using UnityEngine;

/**
 * Параметры вызова стратегии от стреляющего юнита/турели.
 */
public readonly struct TargetingContext {
    public readonly bool CanTargetFlying;
    public readonly float AttackRange;

    public TargetingContext(bool canTargetFlying, float attackRange) {
        CanTargetFlying = canTargetFlying;
        AttackRange = attackRange;
    }
}

/**
 * Strategy pattern для выбора цели: ScriptableObject, на который ссылается UnitConfig/TurretConfig.
 * Базовый класс проводит общий конвейер (танк-провокация -> лучший юнит -> база),
 * наследники переопределяют метрику выбора юнита.
 */
public abstract class TargetingStrategy : ScriptableObject {
    [Tooltip("Предпочитать юнитов базе (иначе выбирается ближайшая/дальнейшая из двух целей)")]
    public bool preferUnits;

    public bool FindTarget(Frame fr, Team team, Vector2 origin, in TargetingContext ctx, out Damageable target) {
        if (TryFindTauntingTank(fr, team, origin, ctx, out var tank)) {
            target = tank;
            return true;
        }

        var hasUnit = TryFindUnit(fr, team, origin, ctx, out var bestUnit);
        var hasBase = TryFindNearestBase(fr, team, origin, out var bestBase, out var baseDistanceSqr);

        if (!hasUnit && !hasBase) {
            target = null;
            return false;
        }

        if (hasUnit && !hasBase) {
            target = bestUnit;
            return true;
        }

        if (!hasUnit) {
            target = bestBase;
            return true;
        }

        if (preferUnits) {
            target = bestUnit;
            return true;
        }

        var unitDistanceSqr = (bestUnit.Position - origin).sqrMagnitude;
        target = PreferUnitOverBase(unitDistanceSqr, baseDistanceSqr) ? (Damageable)bestUnit : (Damageable)bestBase;
        return true;
    }

    /** Может ли база оказаться предпочтительнее юнита (например, Farthest берёт дальнюю цель). */
    protected virtual bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return unitDistanceSqr <= baseDistanceSqr;
    }

    protected abstract bool TryFindUnit(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, out UnitState best);

    protected static bool IsTargetable(Frame fr, UnitState unit, Team team, in TargetingContext ctx) {
        if (unit.Team == team || !unit.IsAlive) return false;
        if (unit.Abilities.IsInvisible(fr.Tick)) return false;
        if (!ctx.CanTargetFlying && unit.Abilities.IsFlying) return false;
        return true;
    }

    private static bool TryFindTauntingTank(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, out UnitState best
    ) {
        best = null;
        var bestDistanceSqr = ctx.AttackRange * ctx.AttackRange;
        if (bestDistanceSqr <= 0f) return false;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.Abilities.Has(UnitAbility.Tank)) continue;
            if (!IsTargetable(fr, unit, team, ctx)) continue;

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = unit;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    private static bool TryFindNearestBase(
        Frame fr, Team team, Vector2 origin, out BaseState best, out float bestDistanceSqr
    ) {
        best = null;
        bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Bases) {
            var baseState = pair.Value;
            if (baseState.Team == team || baseState.Health <= 0) continue;

            var distanceSqr = (baseState.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = baseState;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }
}
