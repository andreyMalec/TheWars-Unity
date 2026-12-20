using UnityEngine;

public sealed class ProjectileSystem : ISystem {
    private const float Epsilon = 0.0001f;

    public void Run(Simulation s, Frame fr) {
        var dt = fr.DeltaTime;
        var ground = s.World.ground;

        foreach (var pair in fr.Projectiles) {
            var projectile = pair.Value;

            projectile.Lifetime -= dt;
            if (!fr.IsBattlePhase || projectile.Lifetime <= 0f) {
                s.ProjectileRemovalRequests.Enqueue(projectile.Id);
                continue;
            }

            // Полёт в 3D: (x, y) — изометрическая плоскость, height — высота над полем
            switch (projectile.Type) {
                case ProjectileType.Linear: MoveLinear(fr, projectile, dt); break;
                case ProjectileType.Homing: MoveHoming(fr, projectile, dt); break;
                case ProjectileType.Ballistic: MoveBallistic(fr, projectile, dt); break;
            }

            // Снаряд приземлился: высота опустилась до уровня поля
            if (projectile.Type == ProjectileType.Ballistic && projectile.Height <= ground) {
                projectile.TargetEntityId = 0;
                s.Events.Publish(new ProjectileEvent.Hit.Ground(projectile.Id));
                SpellUtility.EnqueueOnHit(s, fr, projectile.SourceEntityId, projectile.Id, projectile.Position,
                    projectile.Direction.normalized);
                s.ProjectileRemovalRequests.Enqueue(projectile.Id);
            }
        }
    }

    private void MoveLinear(Frame fr, ProjectileState projectile, float dt) {
        if (projectile.Returning) {
            MoveReturning(fr, projectile, dt);
            return;
        }

        var hasTarget = fr.IsAlive(projectile.TargetEntityId);

        if (!hasTarget) {
            if (fr.FindEnemyInDirection(projectile.Team, projectile.Position, projectile.Direction, out var enemy)) {
                projectile.TargetEntityId = enemy.Id;
            }
        }

        var step = projectile.Speed * dt;
        projectile.Position = projectile.Position.Offset(projectile.Direction * step);
        projectile.Travelled += step;
        ApplyLinearHeight(fr, projectile, dt);

        var config = fr.FindConfig<ProjectileConfig>(projectile.ConfigId);
        if (config.boomerangDistance > 0f && projectile.Travelled >= config.boomerangDistance) {
            projectile.Returning = true;
            projectile.TargetEntityId = projectile.SourceEntityId;
        }
    }

    private void MoveReturning(Frame fr, ProjectileState projectile, float dt) {
        if (!fr.TryGetEntityPosition(projectile.SourceEntityId, out var sourcePosition)) {
            projectile.Lifetime = 0f;
            return;
        }

        var toSource = sourcePosition.Flat - projectile.Position.Flat;
        var distance = toSource.magnitude;
        var step = projectile.Speed * dt;

        if (distance <= step + Epsilon) {
            projectile.Position = projectile.Position.WithFlat(sourcePosition.Flat);
            projectile.Lifetime = 0f;
            return;
        }

        projectile.Direction = toSource / distance;
        projectile.Position = projectile.Position.Offset(projectile.Direction * step);
    }

    /** Прямой снаряд: постоянная вертикальная скорость (к центру цели), не ниже земли. */
    private static void ApplyLinearHeight(Frame fr, ProjectileState projectile, float dt) {
        if (projectile.VerticalVelocity == 0f) return;

        projectile.Height += projectile.VerticalVelocity * dt;
        if (projectile.Height <= 0f) {
            projectile.Height = 0f;
            projectile.VerticalVelocity = 0f;
        }
    }

    private void MoveBallistic(Frame fr, ProjectileState projectile, float dt) {
        var config = fr.FindConfig<ProjectileConfig>(projectile.ConfigId);

        // Горизонтальная скорость постоянна, вертикальная меняется под гравитацией
        projectile.Position = projectile.Position.Offset(projectile.Direction * (projectile.Speed * dt));
        projectile.VerticalVelocity -= config.gravity * dt;
        projectile.Height += projectile.VerticalVelocity * dt;
    }

    private void MoveHoming(Frame fr, ProjectileState projectile, float dt) {
        var dir = projectile.Direction;
        var hasTarget = fr.TryGetEntityPositionAndTeam(projectile.TargetEntityId, out var targetPosition, out _);

        if (!hasTarget) {
            if (fr.FindNearestEnemy(projectile.Team, projectile.Position, out var enemy)) {
                projectile.TargetEntityId = enemy.Id;
                targetPosition = enemy.Position;

                var delta = targetPosition - projectile.Position;
                if (delta.sqrMagnitude > 0.0001f) {
                    dir = delta.normalized;
                }
            }
        }

        // По высоте подруливаем к центру коллайдера цели так, чтобы прийти к нему к моменту подлёта
        if (projectile.TargetEntityId != 0 && AimUtility.TryGetAimPosition(fr, projectile.TargetEntityId, out var aim)) {
            projectile.VerticalVelocity = AimUtility.LinearVerticalVelocity(projectile.Position, aim, projectile.Speed);
        }

        var desiredPosition = projectile.Position.Offset(dir * (projectile.Speed * dt));
        desiredPosition = desiredPosition.WithHeight(Mathf.Max(0f, desiredPosition.height + projectile.VerticalVelocity * dt));
        var movementDirection = desiredPosition.Flat - projectile.Position.Flat;
        var toOther = targetPosition.Flat - projectile.Position.Flat;
        if (Vector2.Dot(movementDirection, toOther) <= 0f) {
            projectile.Position = desiredPosition;
        } else {
            projectile.Direction = dir;
            projectile.Position = desiredPosition;
        }
    }
}
