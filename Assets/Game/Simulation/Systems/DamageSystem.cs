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
                Amount = Mathf.Max(0, Mathf.RoundToInt(projectile.Damage)),
                Source = DamageSource.Projectile,
                HitPoint = hitPoint,
                ProjectileId = projectile.Id,
                OnHit = config.statusOnHit,
                Side = AffectSide.Enemies,
            });

            if (!isBoomerang) {
                // Урон слабеет после каждого пробития
                projectile.Damage *= Mathf.Clamp01(config.pierceDamageMultiplier);
            }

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
            Amount = Mathf.Max(0, Mathf.RoundToInt(projectile.Damage)),
            Source = DamageSource.Projectile,
            ProjectileId = projectile.Id,
            HitPoint = baseState.Position,
            Side = AffectSide.Enemies,
        });

        s.ProjectileRemovalRequests.Enqueue(projectile.Id);
    }

    private void ApplyRequests(Simulation s, Frame fr) {
        while (s.DamageRequests.Count > 0) {
            var request = s.DamageRequests.Dequeue();
            var side = request.Side;

            if (fr.TryFindUnit(request.TargetEntityId, out var unit)) {
                if (!unit.IsAlive) continue;
                if (!IsSideAllowed(fr, request.SourceEntityId, side, unit.Team)) continue;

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

                TriggerSpellOnHit(s, fr, request, unit.Position);

                continue;
            }

            if (fr.TryFindBase(request.TargetEntityId, out var baseState)) {
                if (!IsSideAllowed(fr, request.SourceEntityId, side, baseState.Team)) continue;

                baseState.Health = Math.Max(0, baseState.Health - request.Amount);
                TriggerSpellOnHit(s, fr, request, baseState.Position);
            }
        }
    }

    private static void TriggerSpellOnHit(Simulation s, Frame fr, DamageRequest request, Vector2 targetPosition) {
        // Спелл-урон не должен сам по себе порождать on-hit спеллы (иначе AoE спамит их каждый период)
        if (request.Source != DamageSource.Melee && request.Source != DamageSource.Projectile) return;

        if (!fr.TryGetEntityPosition(request.SourceEntityId, out var sourcePosition)) return;

        var direction = targetPosition - sourcePosition;
        if (direction.sqrMagnitude <= 0.0001f) {
            direction = Vector2.right;
        }

        SpellUtility.EnqueueOnHit(s, fr, request.SourceEntityId, request.ProjectileId, targetPosition,
            direction.normalized);
    }

    private static bool IsSideAllowed(Frame fr, int sourceEntityId, AffectSide side, Team targetTeam) {
        if (!fr.TryGetEntityTeam(sourceEntityId, out var sourceTeam)) {
            // Источник уже исчез (например, DoT после смерти) — урон уже в полёте, не отменяем
            return true;
        }

        return AffectSideUtility.Allows(side, sourceTeam, targetTeam);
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

            case DamageSource.Spell:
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