using UnityEngine;

public sealed class UnitWeaponSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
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

            Damageable target;
            if (fr.TryFindUnit(unit.TargetEntityId, out var targetUnit)) {
                target = targetUnit;
            } else if (fr.TryFindBase(unit.TargetEntityId, out var targetBase)) {
                target = targetBase;
            } else if (fr.TryFindCorpse(unit.TargetEntityId, out var targetCorpse)) {
                target = targetCorpse;
            } else {
                unit.TargetEntityId = 0;
                continue;
            }

            var attackTicks = config.attackTicks.standingMelee;
            AttackType attackType = AttackType.StandingMelee;
            var inMeleeRange = fr.IsInRange(unit.Position, target, config.attackRangeMelee);

            if (config.attackType == UnitAttackType.Melee) {
                if (!inMeleeRange)
                    continue;
            } else {
                if (!fr.IsInRange(unit.Position, target, config.attackRangeRanged))
                    continue;

                if (!inMeleeRange) {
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
        if (targetPosition.x == 0f && targetPosition.y == 0f)
            targetPosition = unit.LastTargetPosition;
        if (unit.Attack.AttackType == AttackType.WalkingRanged || unit.Attack.AttackType == AttackType.StandingRanged) {
            var projectilePosition = UnitColliderUtility.ToWorldPoint(
                config.projectilePosition,
                unit.Position.Flat,
                UnitColliderUtility.IsMirrored(unit.Direction));

            var projConfig = fr.FindConfig<ProjectileConfig>(config.projectileId);
            var direction = (targetPosition.Flat - projectilePosition).normalized;
            var speed = projConfig.speed;
            var verticalVelocity = 0f;

            if (projConfig.type == ProjectileType.Ballistic) {
                var targetVelocity = BallisticsUtility.ResolveTargetVelocity(fr, unit.TargetEntityId);
                fr.TryFindUnit(unit.TargetEntityId, out var targetUnit);
                fr.TryFindBase(unit.TargetEntityId, out var targetBase);
                var targetHeight = targetUnit != null
                    ? targetUnit.Position.height
                    : (targetBase != null ? targetBase.Position.height : 0f);
                var planeVelocity = BallisticsUtility.CalculateAimedBallisticVelocity(
                    projectilePosition,
                    unit.Position.height,
                    targetPosition.Flat,
                    targetHeight,
                    targetVelocity,
                    projConfig.speed,
                    projConfig.gravity,
                    projConfig.highArc,
                    projConfig.autoSwitchArcRoot,
                    out verticalVelocity);
                if (planeVelocity.sqrMagnitude > 0.000001f) {
                    direction = planeVelocity.normalized;
                    speed = planeVelocity.magnitude;
                }
            }

            var state = new ProjectileState {
                Id = fr.GenerateEntityId(),
                ConfigId = projConfig.id,
                Team = unit.Team,
                SourceEntityId = unit.Id,
                TargetEntityId = unit.TargetEntityId,
                Damage = config.damage,
                Position = new EntityPosition(projectilePosition, unit.Position.height),
                Direction = direction,
                Speed = speed,
                VerticalVelocity = verticalVelocity,
                Type = projConfig.type,
                HitsRemaining = 1 + Mathf.Max(0, projConfig.pierceCount),
            };

            fr.AddProjectile(state);
        } else {
            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = unit.Id,
                TargetEntityId = unit.TargetEntityId,
                Amount = config.damage,
                Source = DamageSource.Melee,
                HitPoint = targetPosition,
                OnHit = config.statusOnHit,
                Side = AffectSide.Enemies,
            });
        }
    }
}