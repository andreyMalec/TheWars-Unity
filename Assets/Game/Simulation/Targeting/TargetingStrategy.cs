using UnityEngine;

/**
 * Параметры вызова стратегии от стреляющего юнита/турели.
 */
public readonly struct TargetingContext {
    public readonly bool CanTargetFlying;
    public readonly float AttackRange;
    public readonly int SelfEntityId;

    // Модификаторы выбора цели (задаются на UnitConfig/TurretConfig)
    public readonly UnitTag[] PriorityTags;
    public readonly UnitTag[] ExcludedTags;
    public readonly bool LockTarget;
    public readonly bool TargetCorpse;

    public TargetingContext(
        bool canTargetFlying,
        float attackRange,
        int selfEntityId,
        UnitTag[] priorityTags,
        UnitTag[] excludedTags,
        bool lockTarget,
        bool targetCorpse
    ) {
        CanTargetFlying = canTargetFlying;
        AttackRange = attackRange;
        SelfEntityId = selfEntityId;
        PriorityTags = priorityTags;
        ExcludedTags = excludedTags;
        LockTarget = lockTarget;
        TargetCorpse = targetCorpse;
    }

    public bool HasPriorityTags => PriorityTags is { Length: > 0 };
    public bool HasExcludedTags => ExcludedTags is { Length: > 0 };
}

/**
 * Strategy pattern для выбора цели: ScriptableObject, на который ссылается UnitConfig/TurretConfig.
 * Базовый класс проводит общий конвейер:
 *   фиксация цели -> танк-провокация -> приоритетные теги -> лучший юнит -> база.
 * Наследники переопределяют метрику выбора юнита.
 */
public abstract class TargetingStrategy : ScriptableObject {
    [Tooltip("Предпочитать юнитов базе (иначе выбирается ближайшая/дальнейшая из двух целей)")]
    public bool preferUnits;

    public bool FindTarget(Frame fr, Team team, Vector2 origin, in TargetingContext ctx, out Damageable target) {
        if (TryKeepLockedTarget(fr, team, origin, ctx, out target)) {
            return true;
        }

        if (TryFindTauntingTank(fr, team, origin, ctx, out var tank)) {
            target = tank;
            return true;
        }

        var hasUnit = false;
        UnitState bestUnit = null;

        // Приоритетные теги: сначала ищем только среди них, иначе - среди всех
        if (ctx.HasPriorityTags) {
            hasUnit = TryFindUnit(fr, team, origin, ctx, true, out bestUnit);
        }

        if (!hasUnit) {
            hasUnit = TryFindUnit(fr, team, origin, ctx, false, out bestUnit);
        }

        var hasBase = TryFindNearestBase(fr, team, origin, out var bestBase, out var baseDistanceSqr);

        // Горы трупов — нейтральные препятствия; ближе базы — сначала ломаем гору
        CorpseState bestMountain;
        bool mountainWins;
        float mountainDistanceSqr;
        if (ctx.TargetCorpse) {
            var hasMountain = TryFindNearestMountain(fr, origin, out bestMountain, out mountainDistanceSqr);
            mountainWins = hasMountain && (!hasBase || mountainDistanceSqr < baseDistanceSqr);
        } else {
            mountainWins = false;
            bestMountain = null;
            mountainDistanceSqr = float.MaxValue;
        }

        var hasFallback = hasBase || mountainWins;

        if (!hasUnit && !hasFallback) {
            target = null;
            return false;
        }

        if (hasUnit && !hasFallback) {
            target = bestUnit;
            return true;
        }

        if (!hasUnit) {
            target = mountainWins ? (Damageable)bestMountain : bestBase;
            return true;
        }

        if (preferUnits) {
            target = bestUnit;
            return true;
        }

        var unitDistanceSqr = (bestUnit.Position - origin).sqrMagnitude;
        if (mountainWins) {
            target = PreferUnitOverBase(unitDistanceSqr, mountainDistanceSqr) ? (Damageable)bestUnit : bestMountain;
            return true;
        }

        target = PreferUnitOverBase(unitDistanceSqr, baseDistanceSqr) ? (Damageable)bestUnit : bestBase;
        return true;
    }

    /** Может ли база оказаться предпочтительнее юнита (например, Farthest берёт дальнюю цель). */
    protected virtual bool PreferUnitOverBase(float unitDistanceSqr, float baseDistanceSqr) {
        return unitDistanceSqr <= baseDistanceSqr;
    }

    protected abstract bool TryFindUnit(
        Frame fr,
        Team team,
        Vector2 origin,
        in TargetingContext ctx,
        bool requirePriorityTag,
        out UnitState best
    );

    protected static bool IsTargetable(
        Frame fr, UnitState unit, Team team, in TargetingContext ctx, bool requirePriorityTag
    ) {
        if (unit.Team == team || !unit.IsAlive) return false;
        if (unit.Abilities.IsInvisible(fr.Tick)) return false;
        if (!ctx.CanTargetFlying && unit.Abilities.IsFlying) return false;

        if (ctx.HasExcludedTags && unit.Tags.HasAny(ctx.ExcludedTags)) return false;
        if (requirePriorityTag && !unit.Tags.HasAny(ctx.PriorityTags)) return false;

        return true;
    }

    /**
     * Фиксация: пока цель жива и в радиусе атаки, она не меняется.
     */
    private static bool TryKeepLockedTarget(
        Frame fr, Team team, Vector2 origin, in TargetingContext ctx, out Damageable target
    ) {
        target = null;
        if (!ctx.LockTarget || ctx.SelfEntityId == 0) return false;

        var currentId = 0;
        if (fr.TryFindUnit(ctx.SelfEntityId, out var self)) {
            currentId = self.TargetEntityId;
        } else if (fr.TryFindTurret(ctx.SelfEntityId, out var turret)) {
            currentId = turret.TargetEntityId;
        }

        if (currentId == 0) return false;

        if (fr.TryFindUnit(currentId, out var unit)) {
            if (!IsTargetable(fr, unit, team, ctx, false)) return false;
            if (!InRange(fr, origin, unit, ctx.AttackRange)) return false;

            target = unit;
            return true;
        }

        if (fr.TryFindBase(currentId, out var baseState)) {
            if (baseState.Team == team || baseState.Health <= 0) return false;
            if (!InRange(fr, origin, baseState, ctx.AttackRange)) return false;

            target = baseState;
            return true;
        }

        if (fr.TryFindCorpse(currentId, out var corpse)) {
            if (!corpse.IsMountain || corpse.Health <= 0) return false;
            if (!InRange(fr, origin, corpse, ctx.AttackRange)) return false;

            target = corpse;
            return true;
        }

        return false;
    }

    /** Проверка дистанции до края цели, а не до центра. */
    private static bool InRange(Frame fr, Vector2 origin, Damageable target, float range) {
        if (range <= 0f) return true;

        var halfWidth = 0f;
        if (fr.GetEntityWorldBounds(target.Id, out var min, out var max)) {
            halfWidth = Mathf.Max(
                Mathf.Abs(max.x - target.Position.x),
                Mathf.Abs(target.Position.x - min.x));
        }

        var reach = range + halfWidth;
        return (target.Position - origin).sqrMagnitude <= reach * reach;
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
            if (!IsTargetable(fr, unit, team, ctx, false)) continue;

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

    private static bool TryFindNearestMountain(
        Frame fr, Vector2 origin, out CorpseState best, out float bestDistanceSqr
    ) {
        best = null;
        bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Corpses) {
            var corpse = pair.Value;
            if (!corpse.IsMountain || corpse.Health <= 0) continue;

            var distanceSqr = (corpse.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = corpse;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }
}