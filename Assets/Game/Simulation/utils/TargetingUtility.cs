using UnityEngine;

public static class TargetingUtility {
    private static TargetingStrategy _defaultStrategy;

    public static TargetingContext ContextFor(UnitConfig config, UnitState unit) {
        return new TargetingContext(
            config.attackType == UnitAttackType.Ranged,
            config.attackType == UnitAttackType.Ranged ? config.attackRangeRanged : config.attackRangeMelee,
            unit.Id,
            config.priorityTags,
            config.excludedTags,
            config.lockTarget,
            true);
    }

    public static TargetingContext ContextFor(TurretConfig config, TurretState turret) {
        return new TargetingContext(true, config.attackRange * turret.RangeMultiplier, turret.Id, config.priorityTags, config.excludedTags,
            config.lockTarget, false);
    }

    /**
     * Возвращает стратегию конфига; если она не назначена - встроенную Nearest,
     * чтобы старые ассеты продолжали работать.
     */
    public static TargetingStrategy StrategyFor(UnitConfig config) {
        return config.targetingStrategy != null ? config.targetingStrategy : DefaultStrategy();
    }

    public static TargetingStrategy StrategyFor(TurretConfig config) {
        return config.targetingStrategy != null ? config.targetingStrategy : DefaultStrategy();
    }

    private static TargetingStrategy DefaultStrategy() {
        if (_defaultStrategy == null) {
            _defaultStrategy = ScriptableObject.CreateInstance<NearestTargetingStrategy>();
        }

        return _defaultStrategy;
    }

    public static bool FindNearestEnemy(Frame frame, Team team, Vector2 origin, out Damageable damageable) {
        var bestDistanceSqr = float.MaxValue;
        Damageable best = null;

        foreach (var pair in frame.Units) {
            var unit = pair.Value;
            if (unit.Team == team || !unit.IsAlive) {
                continue;
            }

            if (unit.Abilities.IsInvisible(frame.Tick)) {
                continue;
            }

            var distanceSqr = unit.Position.FlatSqrDistanceTo(origin);
            if (distanceSqr < bestDistanceSqr) {
                bestDistanceSqr = distanceSqr;
                best = unit;
            }
        }

        foreach (var pair in frame.Bases) {
            var baseState = pair.Value;
            if (baseState.Team == team || baseState.Health <= 0) {
                continue;
            }

            var distanceSqr = baseState.Position.FlatSqrDistanceTo(origin);
            if (distanceSqr < bestDistanceSqr) {
                bestDistanceSqr = distanceSqr;
                best = baseState;
            }
        }

        damageable = best;
        return best != null;
    }

    public static bool FindEnemyInDirection(
        Frame frame, Team team, Vector2 origin, Vector2 direction, out Damageable damageable
    ) {
        var bestDistanceSqr = float.MaxValue;
        Damageable best = null;

        foreach (var pair in frame.Units) {
            var unit = pair.Value;
            if (unit.Team == team || !unit.IsAlive) {
                continue;
            }

            if (unit.Abilities.IsInvisible(frame.Tick)) {
                continue;
            }

            var distanceSqr = unit.Position.FlatSqrDistanceTo(origin);
            if (distanceSqr < bestDistanceSqr) {
                var toOther = unit.Position.Flat - origin;
                if (Vector2.Dot(direction, toOther) <= 0f) {
                    continue;
                }

                bestDistanceSqr = distanceSqr;
                best = unit;
            }
        }

        damageable = best;
        return best != null;
    }
}