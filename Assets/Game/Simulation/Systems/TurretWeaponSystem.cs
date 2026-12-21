using UnityEngine;

public sealed class TurretWeaponSystem : ISystem {
    private const float Epsilon = 0.0001f;

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        foreach (var pair in fr.Turrets) {
            var turret = pair.Value;
            var config = fr.FindConfig<TurretConfig>(turret.ConfigId);
            RotateToTarget(fr, turret, config);

            // 1. Выполнить уже начатую атаку
            if (TryAttack(fr, turret, config)) continue;

            // 2. Если сейчас готова новая атака
            if (!CanAttack(fr, turret, config)) continue;

            // Начинаем атаку
            var attack = config.attackTicks[turret.AttackIndex];
            if (attack.type == AttackTickType.Execute) {
                turret.ExecuteTick = fr.Tick + ScaleTicks(attack.value, turret);
            }

            if (turret.AttackIndex == 0) {
                s.Events.Publish(new TurretEvent.AttackStarted(turret.Id));
            }
        }
    }

    /** Тики атаки с учётом множителя скорости атаки турели (больше скорость - меньше тиков). */
    private static int ScaleTicks(int ticks, TurretState turret) {
        if (ticks <= 0) return ticks;
        var speed = Mathf.Max(0.05f, turret.AttackSpeedMultiplier);
        return Mathf.Max(1, Mathf.RoundToInt(ticks / speed));
    }

    private bool TryAttack(Frame fr, TurretState turret, TurretConfig config) {
        if (turret.ExecuteTick > 0 && fr.Tick >= turret.ExecuteTick) {
            ExecuteAttack(fr, turret, config);
            turret.AttackIndex++;
            turret.ExecuteTick = 0;
            var attack = config.attackTicks[turret.AttackIndex];
            if (attack.type == AttackTickType.Recovery) {
                turret.RecoveryTick = fr.Tick + ScaleTicks(attack.value, turret);
                turret.AttackIndex = 0;
            }

            return true;
        }

        return false;
    }

    private bool CanAttack(Frame fr, TurretState turret, TurretConfig config) {
        if (turret.ExecuteTick > 0) return false;
        if (turret.RecoveryTick > fr.Tick) return false;

        // Если это множественная атака, достреливаем все, что есть
        if (turret.AttackIndex > 0) return true;

        if (turret.TargetEntityId == 0) return false;
        if (!fr.TryGetEntityPosition(turret.TargetEntityId, out var targetPosition)) {
            turret.TargetEntityId = 0;
            turret.AttackIndex = 0;
            return false;
        }

        // Запоминаем центр коллайдера цели (по нему же целятся снаряды)
        AimUtility.TryGetAimPosition(fr, turret.TargetEntityId, out var aimPosition);
        turret.LastTargetPosition = aimPosition;

        var targetRadius = fr.GetEntityRadius(turret.TargetEntityId);
        var reach = config.attackRange * turret.RangeMultiplier + targetRadius;
        var inRange = (targetPosition - turret.Position).sqrMagnitude <= reach * reach;

        if (!inRange) {
            turret.AttackIndex = 0;
            return false;
        }

        return true;
    }

    private void RotateToTarget(Frame fr, TurretState turret, TurretConfig config) {
        if (!config.rotateToTarget) {
            turret.Rotation = 0f;
            return;
        }

        if (turret.LastTargetPosition.x == 0f && turret.LastTargetPosition.y == 0f) return;

        var toTarget = turret.LastTargetPosition.Flat - turret.Position.Flat;
        if (toTarget.sqrMagnitude <= Epsilon) return;

        var direction = toTarget.normalized;
        var projectileConfig = fr.FindConfig<ProjectileConfig>(config.projectileId);

        if (projectileConfig.type == ProjectileType.Ballistic) {
            var targetVelocity = BallisticsUtility.ResolveTargetVelocity(fr, turret.TargetEntityId);
            var planeVelocity = BallisticsUtility.CalculateAimedBallisticVelocity(
                turret.Position.Flat,
                turret.Position.height,
                turret.LastTargetPosition.Flat,
                turret.LastTargetPosition.height,
                targetVelocity,
                projectileConfig.speed,
                projectileConfig.gravity,
                projectileConfig.highArc,
                projectileConfig.autoSwitchArcRoot,
                out _);
            direction = planeVelocity.sqrMagnitude > Epsilon ? planeVelocity.normalized : direction;
        }

        turret.Rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
    }

    private void ExecuteAttack(
        Frame fr,
        TurretState turret,
        TurretConfig config
    ) {
        // Целимся в центр коллайдера цели, а не в точку на земле
        AimUtility.TryGetAimPosition(fr, turret.TargetEntityId, out var targetPosition);
        if (targetPosition.x == 0f && targetPosition.y == 0f)
            targetPosition = turret.LastTargetPosition;

        // Точка вылета: x спрайта — вынос ствола вдоль направления прицела по земле, y спрайта — высота
        var muzzleLocal = config.projectilePositions[turret.AttackIndex];
        var aimAngle = turret.Rotation * Mathf.Deg2Rad;
        var aim = new Vector2(Mathf.Cos(aimAngle), Mathf.Sin(aimAngle));
        var projectilePosition = turret.Position.Flat + aim * Mathf.Abs(muzzleLocal.x);
        var projectileHeight = turret.Position.height + muzzleLocal.y;

        var projConfig = fr.FindConfig<ProjectileConfig>(config.projectileId);
        var direction = (targetPosition.Flat - projectilePosition).normalized;
        var speed = projConfig.speed;
        var verticalVelocity = 0f;

        if (projConfig.type == ProjectileType.Ballistic) {
            var targetVelocity = BallisticsUtility.ResolveTargetVelocity(fr, turret.TargetEntityId);
            var planeVelocity = BallisticsUtility.CalculateAimedBallisticVelocity(
                projectilePosition,
                projectileHeight,
                targetPosition.Flat,
                targetPosition.height,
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

        if (projConfig.type != ProjectileType.Ballistic) {
            // Прямой снаряд снижается/поднимается к центру цели
            verticalVelocity = AimUtility.LinearVerticalVelocity(
                new EntityPosition(projectilePosition, projectileHeight), targetPosition, speed);
        }

        var state = new ProjectileState {
            Id = fr.GenerateEntityId(),
            ConfigId = projConfig.id,
            Team = turret.Team,
            SourceEntityId = turret.Id,
            TargetEntityId = turret.TargetEntityId,
            Damage = Mathf.RoundToInt(config.damage * turret.DamageMultiplier),
            Position = new EntityPosition(projectilePosition, projectileHeight),
            Direction = direction,
            Speed = speed,
            VerticalVelocity = verticalVelocity,
            Type = projConfig.type,
            HitsRemaining = 1 + Mathf.Max(0, projConfig.pierceCount),
        };

        fr.AddProjectile(state);
    }
}