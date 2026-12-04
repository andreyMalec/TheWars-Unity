using UnityEngine;

public sealed class TargetingOptions {
    public TargetingMode Mode = TargetingMode.Nearest;
    public bool PreferUnits;
    public float ClusterRadius = 3f;
    public int ClusterMinUnits = 2;

    public bool CanTargetFlying = true;

    // Радиус, в котором цель может нас затанковать (агрессия танка работает только в зоне атаки)
    public float AttackRange;
}

public static class TargetingUtility {
    public static TargetingOptions OptionsFor(UnitConfig config) {
        return new TargetingOptions {
            Mode = config.targetingMode,
            PreferUnits = config.preferUnits,
            ClusterRadius = config.clusterRadius,
            ClusterMinUnits = config.clusterMinUnits,
            CanTargetFlying = config.attackType == UnitAttackType.Ranged,
            AttackRange = config.attackType == UnitAttackType.Ranged
                ? config.attackRangeRanged
                : config.attackRangeMelee,
        };
    }

    public static TargetingOptions OptionsFor(TurretConfig config) {
        return new TargetingOptions {
            Mode = config.targetingMode,
            PreferUnits = config.preferUnits,
            ClusterRadius = config.clusterRadius,
            ClusterMinUnits = config.clusterMinUnits,
            CanTargetFlying = true,
            AttackRange = config.attackRange,
        };
    }

    public static bool FindTarget(
        Frame frame, Team team, Vector2 origin, TargetingOptions options, out Damageable damageable
    ) {
        if (TryFindTauntingTank(frame, team, origin, options, out var tank)) {
            damageable = tank;
            return true;
        }

        bool hasUnit;
        UnitState bestUnit;
        if (options.Mode == TargetingMode.Cluster) {
            hasUnit = TryFindCluster(frame, team, origin, options, out bestUnit);
        } else {
            hasUnit = TryFindUnit(frame, team, origin, options, out bestUnit);
        }

        var hasBase = TryFindNearestBase(frame, team, origin, out var bestBase, out var baseDistanceSqr);

        if (!hasUnit && !hasBase) {
            damageable = null;
            return false;
        }

        if (hasUnit && !hasBase) {
            damageable = bestUnit;
            return true;
        }

        if (!hasUnit) {
            damageable = bestBase;
            return true;
        }

        if (options.PreferUnits) {
            damageable = bestUnit;
            return true;
        }

        var unitDistanceSqr = (bestUnit.Position - origin).sqrMagnitude;
        damageable = options.Mode switch {
            TargetingMode.Furthest => unitDistanceSqr >= baseDistanceSqr ? (Damageable)bestUnit : (Damageable)bestBase,
            TargetingMode.Fastest => bestUnit,
            TargetingMode.Cluster => bestUnit,
            _ => unitDistanceSqr <= baseDistanceSqr ? (Damageable)bestUnit : (Damageable)bestBase,
        };
        return true;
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

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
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

            var distanceSqr = (baseState.Position - origin).sqrMagnitude;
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

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            if (distanceSqr < bestDistanceSqr) {
                var toOther = unit.Position - origin;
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

    private static bool TryFindTauntingTank(
        Frame frame, Team team, Vector2 origin, TargetingOptions options, out UnitState best
    ) {
        best = null;
        var bestDistanceSqr = options.AttackRange * options.AttackRange;
        if (bestDistanceSqr <= 0f) return false;

        foreach (var pair in frame.Units) {
            var unit = pair.Value;
            if (!unit.Abilities.Has(UnitAbility.Tank)) continue;
            if (!IsTargetable(frame, unit, team, options)) continue;

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = unit;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    private static bool TryFindUnit(
        Frame frame, Team team, Vector2 origin, TargetingOptions options, out UnitState best
    ) {
        best = null;
        var bestMetric = 0f;

        foreach (var pair in frame.Units) {
            var unit = pair.Value;
            if (!IsTargetable(frame, unit, team, options)) continue;

            var distanceSqr = (unit.Position - origin).sqrMagnitude;
            var metric = options.Mode switch {
                TargetingMode.Furthest => distanceSqr,
                TargetingMode.Fastest => unit.Stats.Get(StatType.MoveSpeed),
                _ => -distanceSqr,
            };

            if (best != null && metric <= bestMetric) continue;

            best = unit;
            bestMetric = metric;
        }

        return best != null;
    }

    private static bool TryFindCluster(
        Frame frame, Team team, Vector2 origin, TargetingOptions options, out UnitState best
    ) {
        best = null;
        var bestCount = 0;
        var bestDistanceSqr = float.MaxValue;
        var radiusSqr = options.ClusterRadius * options.ClusterRadius;

        foreach (var pair in frame.Units) {
            var center = pair.Value;
            if (!IsTargetable(frame, center, team, options)) continue;

            var count = 0;
            foreach (var otherPair in frame.Units) {
                var other = otherPair.Value;
                if (!IsTargetable(frame, other, team, options)) continue;
                if ((other.Position - center.Position).sqrMagnitude <= radiusSqr) {
                    count++;
                }
            }

            if (count < options.ClusterMinUnits) continue;

            var distanceSqr = (center.Position - origin).sqrMagnitude;
            if (best != null && (count < bestCount || (count == bestCount && distanceSqr >= bestDistanceSqr))) {
                continue;
            }

            best = center;
            bestCount = count;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    private static bool TryFindNearestBase(
        Frame frame, Team team, Vector2 origin, out BaseState best, out float bestDistanceSqr
    ) {
        best = null;
        bestDistanceSqr = float.MaxValue;

        foreach (var pair in frame.Bases) {
            var baseState = pair.Value;
            if (baseState.Team == team || baseState.Health <= 0) continue;

            var distanceSqr = (baseState.Position - origin).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = baseState;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    private static bool IsTargetable(Frame frame, UnitState unit, Team team, TargetingOptions options) {
        if (unit.Team == team || !unit.IsAlive) return false;
        if (unit.Abilities.IsInvisible(frame.Tick)) return false;
        if (!options.CanTargetFlying && unit.Abilities.IsFlying) return false;
        return true;
    }
}