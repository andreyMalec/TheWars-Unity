using System;
using UnityEngine;

public sealed class DamageSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        foreach (var pair in fr.Projectiles) {
            var projectile = pair.Value;
            var config = fr.FindConfig<ProjectileConfig>(projectile.ConfigId);

            TryDamageUnits(s, fr, projectile, config);
            TryDamageBase(s, fr, projectile, config);
        }

        ApplyRequests(s, fr);
    }

    private void TryDamageUnits(Simulation s, Frame fr, ProjectileState projectile, ProjectileConfig config) {
        var isBoomerang = config.boomerangDistance > 0f;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (unit.Team == projectile.Team) continue;
            if (!unit.IsAlive) continue;
            if (unit.Abilities.IsInvisible(fr.Tick)) continue;
            if (projectile.HitTargets.Contains(unit.Id)) continue;
            if (!isBoomerang && projectile.HitsRemaining <= 0) continue;

            var unitConfig = fr.FindConfig<UnitConfig>(unit.ConfigId);
            var targetRadius = UnitColliderUtility.GetRadius(unitConfig);
            var hitDistance = config.radius + targetRadius;
            var toTarget = unit.Position - projectile.Position;
            if (toTarget.sqrMagnitude > hitDistance * hitDistance) continue;

            projectile.HitTargets.Add(unit.Id);
            if (!isBoomerang) projectile.HitsRemaining--;

            UnitColliderUtility.RayPolygonIntersection(
                projectile.Position,
                toTarget,
                UnitColliderUtility.IsMirrored(unit.Direction),
                unit.Position, unitConfig.collider, out var hitPoint);

            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = projectile.SourceEntityId,
                TargetEntityId = unit.Id,
                Amount = projectile.Damage,
                Source = DamageSource.Projectile,
                HitPoint = hitPoint,
                ProjectileId = projectile.Id,
                OnHit = config.statusOnHit,
            });

            if (!isBoomerang && projectile.HitsRemaining <= 0) {
                s.ProjectileRemovalRequests.Enqueue(projectile.Id);
                return;
            }
        }
    }

    private void TryDamageBase(Simulation s, Frame fr, ProjectileState projectile, ProjectileConfig config) {
        if (!fr.TryFindBase(projectile.TargetEntityId, out var baseState)) return;

        var hitDistance = config.radius;
        var toTarget = baseState.Position - projectile.Position;
        if (toTarget.sqrMagnitude > hitDistance * hitDistance) return;

        s.DamageRequests.Enqueue(new DamageRequest {
            SourceEntityId = projectile.SourceEntityId,
            TargetEntityId = projectile.TargetEntityId,
            Amount = projectile.Damage,
            Source = DamageSource.Projectile,
        });

        s.ProjectileRemovalRequests.Enqueue(projectile.Id);
    }

    private void ApplyRequests(Simulation s, Frame fr) {
        while (s.DamageRequests.Count > 0) {
            var request = s.DamageRequests.Dequeue();

            if (fr.TryFindUnit(request.TargetEntityId, out var unit)) {
                if (!unit.IsAlive) continue;

                var negated = ResolveNegation(s, fr, request, unit);
                if (negated != HitNegateReason.None) {
                    // Отменённый хит не наносит урона и не порождает побочных эффектов (статусы, кровь, события попадания)
                    s.Events.Publish(new UnitEvent.HitNegated(unit.Id, negated));
                    continue;
                }

                unit.Health -= request.Amount;
                Debug.Log(
                    $"[DamageSystem] Unit (Team {unit.Team}, Config {unit.ConfigId}) took {request.Amount} damage. Remaining health: {unit.Health}");

                StatusUtility.EnqueueOnHit(s, request.OnHit, request.SourceEntityId, unit.Id);

                if (request.Source == DamageSource.Instant) continue;

                s.Events.Publish(new UnitEvent.DamageTaken(unit.Id, request.HitPoint));
                if (request.ProjectileId != 0) {
                    s.Events.Publish(new ProjectileEvent.Hit.Unit(request.ProjectileId, request.HitPoint, unit));
                }

                continue;
            }

            if (fr.TryFindBase(request.TargetEntityId, out var baseState)) {
                baseState.Health = Math.Max(0, baseState.Health - request.Amount);
            }
        }
    }

    private HitNegateReason ResolveNegation(Simulation s, Frame fr, DamageRequest request, UnitState unit) {
        var abilities = unit.Abilities;

        switch (request.Source) {
            case DamageSource.Melee:
                if (abilities.IsFlying) return HitNegateReason.Flying;
                return TryParry(s, fr, fr.FindConfig<UnitConfig>(unit.ConfigId), unit, request)
                    ? HitNegateReason.Parry
                    : HitNegateReason.None;

            case DamageSource.Projectile:
                if (abilities.EvadeCharges > 0) {
                    abilities.EvadeCharges--;
                    return HitNegateReason.Evade;
                }

                if (abilities.ShieldHits > 0) {
                    abilities.ShieldHits--;
                    return HitNegateReason.Shield;
                }

                return HitNegateReason.None;

            default:
                return HitNegateReason.None;
        }
    }

    private bool TryParry(Simulation s, Frame fr, UnitConfig config, UnitState unit, DamageRequest request) {
        if (!unit.Abilities.Has(UnitAbility.Parry)) return false;
        if (unit.Abilities.ParryReadyTick > fr.Tick) return false;

        unit.Abilities.ParryReadyTick = fr.Tick + Mathf.RoundToInt(config.parryCooldown * Simulation.TickRate);

        s.StatusRequests.Enqueue(new StatusRequest {
            SourceEntityId = unit.Id,
            TargetEntityId = request.SourceEntityId,
            Spec = config.parryEffect.ToSpec(0),
        });

        return true;
    }
}