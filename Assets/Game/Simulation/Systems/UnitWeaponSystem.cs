using UnityEngine;

public sealed class UnitWeaponSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);

            // 1. Выполнить уже начатую атаку
            if (unit.Attack.ExecuteTick > 0 && fr.Tick >= unit.Attack.ExecuteTick) {
                ExecuteAttack(s, fr, unit, config);
                unit.Attack.ExecuteTick = 0;
                AttackTicks[] attacks;
                switch (unit.Attack.AttackType) {
                    case AttackType.WalkingRanged:
                        attacks = config.attackTicks.walkingRanged;
                        break;
                    case AttackType.StandingRanged:
                        attacks = config.attackTicks.standingRanged;
                        break;
                    default:
                        attacks = config.attackTicks.standingMelee;
                        break;
                }

                unit.Attack.AttackIndex++;
                var attack = attacks[unit.Attack.AttackIndex];
                if (attack.type == AttackTickType.Recovery) {
                    unit.Attack.RecoveryTick = fr.Tick + attack.value;
                    unit.Attack.AttackIndex = 0;
                }

                continue;
            }

            // 2. Если сейчас готова новая атака
            if (unit.Statuses.BlocksAttack) continue;
            if (unit.Abilities.IsInvisible(fr.Tick)) continue;
            if (unit.Attack.ExecuteTick > 0) continue;
            if (unit.Attack.RecoveryTick > fr.Tick) continue;
            if (unit.TargetEntityId == 0) continue;
            if (!fr.TryGetEntityPositionAndTeam(unit.TargetEntityId, out var targetPosition, out _)) {
                unit.TargetEntityId = 0;
                continue;
            }

            unit.LastTargetPosition = targetPosition;

            if (!fr.GetEntityWorldBounds(unit.TargetEntityId, out var targetMin, out var targetMax)) {
                unit.TargetEntityId = 0;
                continue;
            }

            var mirrored = UnitColliderUtility.IsMirrored(unit.Direction);
            var facingSign = mirrored ? -1f : 1f;
            UnitColliderUtility.GetWorldColliderBox(config.colliderBox, unit.Position, mirrored, out var selfMin,
                out var selfMax);

            var attackTicks = config.attackTicks.standingMelee;
            AttackType attackType = AttackType.StandingMelee;

            // Melee range box: anchored at the unit origin, extending attackRangeMelee along the facing
            // direction (matches UnitConfigBaker's melee gizmo line), using the unit's own collider height.
            var meleeFar = unit.Position.x + config.attackRangeMelee * facingSign;
            var meleeMin = new Vector2(Mathf.Min(unit.Position.x, meleeFar), selfMin.y);
            var meleeMax = new Vector2(Mathf.Max(unit.Position.x, meleeFar), selfMax.y);
            var meleeIntersects = AabbUtility.Intersects(meleeMin, meleeMax, targetMin, targetMax);

            if (config.attackType == UnitAttackType.Melee) {
                if (!meleeIntersects)
                    continue;
            } else {
                // Ranged range box: anchored at the projectile spawn point (matches the ranged gizmo line).
                var projectileStart =
                    UnitColliderUtility.ToWorldPoint(config.projectilePosition, unit.Position, mirrored);
                var rangedFar = projectileStart.x + config.attackRangeRanged * facingSign;
                var rangedMin = new Vector2(Mathf.Min(projectileStart.x, rangedFar), selfMin.y);
                var rangedMax = new Vector2(Mathf.Max(projectileStart.x, rangedFar), selfMax.y);
                var rangedIntersects = AabbUtility.Intersects(rangedMin, rangedMax, targetMin, targetMax);

                if (!rangedIntersects)
                    continue;

                if (!meleeIntersects) {
                    if (unit.IsMoving) {
                        attackType = AttackType.WalkingRanged;
                        attackTicks = config.attackTicks.walkingRanged;
                    } else {
                        attackType = AttackType.StandingRanged;
                        attackTicks = config.attackTicks.standingRanged;
                    }
                }
            }

            // Начинаем атаку
            unit.Attack.ExecuteTick = fr.Tick + attackTicks[unit.Attack.AttackIndex].value;
            unit.Attack.AttackType = attackType;
            s.Events.Publish(new UnitEvent.AttackStarted(unit.Id, attackType));
        }
    }

    private void ExecuteAttack(
        Simulation s,
        Frame fr,
        UnitState unit,
        UnitConfig config
    ) {
        fr.TryGetEntityPosition(unit.TargetEntityId, out var targetPosition);
        if (targetPosition == Vector2.zero)
            targetPosition = unit.LastTargetPosition;
        if (unit.Attack.AttackType == AttackType.WalkingRanged || unit.Attack.AttackType == AttackType.StandingRanged) {
            var projectilePosition = UnitColliderUtility.ToWorldPoint(
                config.projectilePosition,
                unit.Position,
                UnitColliderUtility.IsMirrored(unit.Direction));

            var projConfig = fr.FindConfig<ProjectileConfig>(config.projectileId);
            var direction = (targetPosition - projectilePosition).normalized;
            var velocity = Vector2.zero;

            if (projConfig.type == ProjectileType.Ballistic) {
                var targetVelocity = BallisticsUtility.ResolveTargetVelocity(fr, unit.TargetEntityId);
                direction = BallisticsUtility.CalculateAimedBallisticDirection(
                    projectilePosition,
                    targetPosition,
                    targetVelocity,
                    projConfig.speed,
                    projConfig.gravity,
                    projConfig.highArc,
                    projConfig.autoSwitchArcRoot);
                velocity = direction * projConfig.speed;
            }

            var state = new ProjectileState {
                Id = fr.GenerateEntityId(),
                ConfigId = projConfig.id,
                Team = unit.Team,
                SourceEntityId = unit.Id,
                TargetEntityId = unit.TargetEntityId,
                Damage = config.damage,
                Position = projectilePosition,
                Direction = direction,
                Velocity = velocity,
                Speed = projConfig.speed,
                Type = projConfig.type,
                HitsRemaining = 1 + Mathf.Max(0, projConfig.pierceCount),
            };

            fr.AddProjectile(state);
        } else {
            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = unit.Id,
                TargetEntityId = unit.TargetEntityId,
                Amount = config.damage
            });
            StatusUtility.EnqueueOnHit(s, config.statusOnHit, unit.Id, unit.TargetEntityId);
            s.Events.Publish(new UnitEvent.DamageTaken(unit.TargetEntityId, targetPosition));
        }
    }
}