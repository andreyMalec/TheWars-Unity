using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class DamageSystem : ISystem {
    private readonly List<StatusEffectSpec> _removed = new();

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        foreach (var pair in fr.Projectiles) {
            var projectile = pair.Value;
            var config = fr.FindConfig<ProjectileConfig>(projectile.ConfigId);

            TryDamageCorpses(s, fr, projectile, config);
            TryDamageUnits(s, fr, projectile, config);
            TryDamageBase(s, fr, projectile, config);
        }

        ApplyRequests(s, fr);
    }

    /**
     * Гора трупов — физическое препятствие: снаряд врезается в неё и не летит дальше.
     * Своя или вражеская — неважно, куча блокирует всех.
     */
    private void TryDamageCorpses(Simulation s, Frame fr, ProjectileState projectile, ProjectileConfig config) {
        var isBoomerang = config.boomerangDistance > 0f;

        foreach (var pair in fr.Corpses) {
            var corpse = pair.Value;
            if (!corpse.IsMountain || corpse.Health <= 0) continue;
            if (projectile.HitTargets.Contains(corpse.Id)) continue;
            if (!isBoomerang && projectile.HitsRemaining <= 0) continue;

            var corpseConfig = fr.FindConfig<CorpseConfig>(corpse.ConfigId);
            var pileRadius = corpseConfig != null ? corpseConfig.RadiusFor(corpse.Tier) : 1f;
            var hitDistance = config.radius + pileRadius;
            var toTarget = corpse.Position.Flat - projectile.Position.Flat;
            if (toTarget.sqrMagnitude > hitDistance * hitDistance) continue;

            projectile.HitTargets.Add(corpse.Id);
            if (!isBoomerang) projectile.HitsRemaining--;

            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = projectile.SourceEntityId,
                TargetEntityId = corpse.Id,
                Amount = Mathf.Max(0, Mathf.RoundToInt(projectile.Damage)),
                Source = DamageSource.Projectile,
                HitPoint = corpse.Position,
                ProjectileId = projectile.Id,
                Side = AffectSide.Everything,
            });

            if (!isBoomerang) {
                projectile.Damage *= Mathf.Clamp01(config.pierceDamageMultiplier);
            }

            if (!isBoomerang && projectile.HitsRemaining <= 0) {
                s.ProjectileRemovalRequests.Enqueue(projectile.Id);
                return;
            }
        }
    }

    /**
     * Обычный снаряд попадает только в свою цель и пролетает сквозь остальных юнитов.
     * Снаряд с пробитием (pierceCount > 0) и бумеранг задевают всех врагов на пути.
     */
    public static bool HitsOnlyTarget(ProjectileConfig config) {
        return config.pierceCount <= 0 && config.boomerangDistance <= 0f;
    }

    private void TryDamageUnits(Simulation s, Frame fr, ProjectileState projectile, ProjectileConfig config) {
        var isBoomerang = config.boomerangDistance > 0f;
        var onlyTarget = HitsOnlyTarget(config);
        if (onlyTarget && !fr.Units.ContainsKey(projectile.TargetEntityId)) return;

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (onlyTarget && unit.Id != projectile.TargetEntityId) continue;
            if (unit.Team == projectile.Team) continue;
            if (!unit.IsAlive) continue;
            if (unit.Abilities.IsInvisible(fr.Tick)) continue;
            if (projectile.HitTargets.Contains(unit.Id)) continue;
            if (!isBoomerang && projectile.HitsRemaining <= 0) continue;

            var unitConfig = fr.FindConfig<UnitConfig>(unit.ConfigId);
            var targetRadius = UnitColliderUtility.GetRadius(unitConfig);
            var hitDistance = config.radius + targetRadius;
            var toTarget = unit.Position.Flat - projectile.Position.Flat;
            if (toTarget.sqrMagnitude > hitDistance * hitDistance) continue;

            projectile.HitTargets.Add(unit.Id);
            if (!isBoomerang) projectile.HitsRemaining--;

            // Точка попадания — пересечение траектории снаряда с коллайдером юнита (плоскость X / высота)
            var hitPoint = UnitColliderUtility.ColliderHitPoint(
                unit,
                unitConfig,
                projectile.Position,
                projectile.Direction * projectile.Speed,
                projectile.VerticalVelocity);

            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = projectile.SourceEntityId,
                TargetEntityId = unit.Id,
                Amount = Mathf.Max(0, Mathf.RoundToInt(projectile.Damage)),
                Source = DamageSource.Projectile,
                HitPoint = hitPoint,
                ProjectileId = projectile.Id,
                OnHit = config.statusOnHit,
                Side = AffectSide.Enemies,
                Unavoidable = projectile.Unavoidable,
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

        var baseConfig = fr.FindConfig<BaseConfig>(baseState.ConfigId);
        var baseRadius = baseConfig != null ? BaseBoundsUtility.GetRadius(baseConfig) : 0f;
        var hitDistance = config.radius + baseRadius;
        var toTarget = baseState.Position.Flat - projectile.Position.Flat;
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
                if (!IsSideAllowed(fr, request.SourceEntityId, side, unit.Team)) {
                    SimLog.Log(LogCategory.Damage,
                        $"{request.Source} урон {SimLog.Name(request.SourceEntityId)} -> {SimLog.Name(unit)} отброшен: сторона {side}");
                    continue;
                }

                var negated = ResolveNegation(s, fr, request, unit);
                if (negated != HitNegateReason.None) {
                    // Отменённый хит не наносит урона и не порождает побочных эффектов (статусы, кровь, события попадания)
                    SimLog.Log(LogCategory.Damage,
                        $"{request.Source} удар {SimLog.Name(request.SourceEntityId)} -> {SimLog.Name(unit)} ({request.Amount}) отменён: {negated}" +
                        $" [щит {unit.Abilities.ShieldHits}, уклонения {unit.Abilities.EvadeCharges}]");
                    s.Events.Publish(new UnitEvent.HitNegated(unit.Id, negated));
                    continue;
                }

                var amount = ModifyIncomingDamage(fr, request, unit);
                amount += TryShatter(s, fr, unit, amount);

                var healthBefore = unit.Health;
                LoseHealth(fr, unit, amount, request.SourceEntityId, true);
                SimLog.Log(LogCategory.Damage,
                    $"{request.Source} {SimLog.Name(request.SourceEntityId)} -> {SimLog.Name(unit)}: {request.Amount} => {amount} урона" +
                    $"{(request.Unavoidable ? " (неотразимый)" : "")}, HP {healthBefore} -> {SimLog.Hp(unit)}");

                TryReflect(s, fr, request, unit, amount);
                TryCarapace(s, fr, request, unit);

                StatusUtility.EnqueueOnHit(s, request.OnHit, request.SourceEntityId, unit.Id);

                if (request.Source is DamageSource.Instant or DamageSource.Reflect) continue;

                s.Events.Publish(new UnitEvent.DamageTaken(unit.Id, request.HitPoint, request.SourceEntityId));
                if (request.ProjectileId != 0) {
                    s.Events.Publish(new ProjectileEvent.Hit.Unit(request.ProjectileId, request.HitPoint, unit));
                }

                TriggerSpellOnHit(s, fr, request, unit.Position);

                continue;
            }

            if (fr.TryFindCorpse(request.TargetEntityId, out var corpseState)) {
                if (corpseState.Health <= 0) continue;

                // Гора нейтральна: любой урон по ней проходит, проверка команды не нужна
                corpseState.Health = Math.Max(0, corpseState.Health - request.Amount);
                SimLog.Log(LogCategory.Damage,
                    $"{request.Source} {SimLog.Name(request.SourceEntityId)} -> Corpse#{corpseState.Id}: {request.Amount} урона, HP {corpseState.Health}/{corpseState.MaxHealth}");
                TriggerSpellOnHit(s, fr, request, corpseState.Position);
                continue;
            }

            if (fr.TryFindBase(request.TargetEntityId, out var baseState)) {
                if (!IsSideAllowed(fr, request.SourceEntityId, side, baseState.Team)) continue;

                var baseHealthBefore = baseState.Health;
                baseState.Health = Math.Max(0, baseState.Health - request.Amount);
                BattleStatsUtility.Record(fr, request.SourceEntityId, BattleStat.BaseDamage, baseHealthBefore - baseState.Health);
                SimLog.Log(LogCategory.Damage,
                    $"{request.Source} {SimLog.Name(request.SourceEntityId)} -> {SimLog.Name(baseState.Id)}: {request.Amount} урона, HP {baseState.Health}/{baseState.MaxHealth}");
                TriggerSpellOnHit(s, fr, request, baseState.Position);
            }
        }
    }

    private static void TriggerSpellOnHit(Simulation s, Frame fr, DamageRequest request, EntityPosition targetPosition) {
        // Спелл-урон не должен сам по себе порождать on-hit спеллы (иначе AoE спамит их каждый период)
        if (request.Source != DamageSource.Melee && request.Source != DamageSource.Projectile) return;

        if (!fr.TryGetEntityPosition(request.SourceEntityId, out var sourcePosition)) return;

        var direction = targetPosition.Flat - sourcePosition.Flat;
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
                if (request.Unavoidable) return HitNegateReason.None;
                return TryParry(s, fr, fr.FindConfig<UnitConfig>(unit.ConfigId), unit, request)
                    ? HitNegateReason.Parry
                    : HitNegateReason.None;

            case DamageSource.Projectile:
                if (!request.Unavoidable && abilities.Has(UnitAbility.Evasive) && abilities.EvadeCharges > 0) {
                    abilities.EvadeCharges--;
                    return HitNegateReason.Evade;
                }

                if (abilities.Has(UnitAbility.Shielded) && abilities.ShieldHits > 0) {
                    abilities.ShieldHits--;
                    return HitNegateReason.Shield;
                }

                return HitNegateReason.None;

            case DamageSource.Spell:
                if (abilities.Has(UnitAbility.Shielded) && abilities.ShieldHits > 0) {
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

        // Украденное парирование (Вдохновлённый) работает с параметрами жертвы
        config = unit.Abilities.ParamsFor(UnitAbility.Parry, config);
        if (config == null) return false;

        unit.Abilities.ParryReadyTick = fr.Tick + Mathf.RoundToInt(config.parryCooldown * Simulation.TickRate);
        SimLog.Log(LogCategory.Ability,
            $"{SimLog.Name(unit)} парирует удар {SimLog.Name(request.SourceEntityId)}" +
            $"{(config.parryEffect != null ? ", накладывает " + config.parryEffect.name : "")}; перезарядка {config.parryCooldown}с");
        if (config.parryEffect == null) return true;

        s.StatusRequests.Enqueue(new StatusRequest {
            SourceEntityId = unit.Id,
            TargetEntityId = request.SourceEntityId,
            Spec = config.parryEffect.ToSpec(0),
        });

        return true;
    }

    /**
     * Модификаторы урона по юниту: бонусы атакующего (Охотник, Палач) для атак
     * и множитель входящего урона цели (Уязвимость, Непробиваемый и прочие модификаторы DamageTaken).
     */
    private static int ModifyIncomingDamage(Frame fr, DamageRequest request, UnitState target) {
        var amount = (float)request.Amount;

        if (request.Source is DamageSource.Melee or DamageSource.Projectile &&
            fr.TryGetUnit(request.SourceEntityId, out var attacker, out var attackerConfig) && attackerConfig != null) {
            var bonus = 0f;
            var abilities = attacker.Abilities;

            if (abilities.Has(UnitAbility.Hunter)) {
                var hunter = abilities.ParamsFor(UnitAbility.Hunter, attackerConfig);
                if (target.Tags.HasAny(hunter.huntedTags)) {
                    bonus += hunter.hunterBonus;
                    SimLog.Log(LogCategory.Ability,
                        $"Охотник {SimLog.Name(attacker)}: {SimLog.Name(target)} - добыча, +{hunter.hunterBonus:P0} урона");
                }
            }

            if (abilities.Has(UnitAbility.Executioner) && target.MaxHealth > 0) {
                var executioner = abilities.ParamsFor(UnitAbility.Executioner, attackerConfig);
                if (target.Health <= target.MaxHealth * executioner.executeThreshold) {
                    bonus += executioner.executeBonus;
                    SimLog.Log(LogCategory.Ability,
                        $"Палач {SimLog.Name(attacker)}: {SimLog.Name(target)} HP {SimLog.Hp(target)} ниже порога {executioner.executeThreshold:P0}, +{executioner.executeBonus:P0} урона");
                }
            }

            amount *= 1f + bonus;
        }

        var taken = target.Stats.Get(StatType.DamageTaken);
        if (!Mathf.Approximately(taken, 1f)) {
            SimLog.Log(LogCategory.Damage, $"{SimLog.Name(target)} множитель входящего урона x{taken:0.##}");
        }

        amount *= taken;
        return Mathf.Max(0, Mathf.RoundToInt(amount));
    }

    /**
     * Заморозка: достаточно сильный удар раскалывает лёд — статус снимается, наносится доп. урон.
     * Возвращает доп. урон.
     */
    private int TryShatter(Simulation s, Frame fr, UnitState unit, int amount) {
        if (!unit.Statuses.Frozen || amount <= 0) return 0;

        var statuses = unit.Statuses.Statuses;
        var bonus = 0;
        var shatter = false;

        for (var i = 0; i < statuses.Count; i++) {
            var spec = statuses[i].Spec;
            if (spec.Type != StatusEffectType.Frozen) continue;
            // Порог округляется до целого: 100 * 0.15f во float даёт 15.0000005 и удар в 15 не проходил бы
            if (amount < Mathf.RoundToInt(unit.MaxHealth * spec.ShatterThreshold)) continue;

            shatter = true;
            bonus = Mathf.Max(bonus, Mathf.RoundToInt(amount * spec.ShatterBonus));
        }

        if (!shatter) return 0;

        SimLog.Log(LogCategory.Status,
            $"{SimLog.Name(unit)}: лёд расколот ударом {amount} (>= порога), доп. урон {bonus}");
        _removed.Clear();
        unit.Statuses.RemoveWhere(spec => spec.Type == StatusEffectType.Frozen, _removed);
        PublishRemoved(s, unit.Id);
        return bonus;
    }

    /**
     * Списание здоровья: часть урона уходит связанным юнитам (Linked), Предсмертный удар
     * не даёт умереть до последней атаки.
     */
    public static void LoseHealth(Frame fr, UnitState unit, int amount, int sourceEntityId, bool shareWithLinked) {
        if (!unit.IsAlive || amount <= 0) return;

        if (shareWithLinked) {
            amount = LinkUtility.Share(fr, unit, amount,
                (partner, portion) => LoseHealth(fr, partner, portion, sourceEntityId, false));
        }

        if (sourceEntityId != 0) unit.LastDamageSourceId = sourceEntityId;

        var abilities = unit.Abilities;
        var healthBefore = unit.Health;
        if (abilities.DyingStrikeActive) {
            unit.Health = Mathf.Max(1, unit.Health - amount);
            BattleStatsUtility.Damage(fr, unit, sourceEntityId, healthBefore - unit.Health);
            SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} Предсмертный удар: не может умереть, HP {unit.Health}");
            return;
        }

        if (unit.Health - amount <= 0 && abilities.Has(UnitAbility.DyingStrike) && !abilities.DyingStrikeUsed) {
            var config = abilities.ParamsFor(UnitAbility.DyingStrike, fr.FindConfig<UnitConfig>(unit.ConfigId));
            var seconds = config != null ? config.dyingStrikeMaxSeconds : 3f;

            abilities.DyingStrikeUsed = true;
            abilities.DyingStrikeActive = true;
            abilities.DyingStrikeDeadlineTick = fr.Tick + Mathf.Max(1, SpellUtility.SecondsToTicks(seconds));
            unit.Health = 1;
            BattleStatsUtility.Damage(fr, unit, sourceEntityId, healthBefore - 1);
            SimLog.Log(LogCategory.Ability,
                $"{SimLog.Name(unit)} получил смертельный урон ({amount}) - Предсмертный удар: живёт до последней атаки (макс. {seconds}с)");
            return;
        }

        unit.Health -= amount;
        BattleStatsUtility.Damage(fr, unit, sourceEntityId, Mathf.Min(amount, healthBefore));
    }

    /** Шипастый: часть полученного от атаки урона возвращается атакующему юниту. */
    private static void TryReflect(Simulation s, Frame fr, DamageRequest request, UnitState unit, int amount) {
        if (amount <= 0) return;
        if (request.Source is not (DamageSource.Melee or DamageSource.Projectile)) return;
        if (!unit.Abilities.Has(UnitAbility.Spiky)) return;
        if (!fr.TryFindUnit(request.SourceEntityId, out var attacker) || !attacker.IsAlive) return;

        var config = unit.Abilities.ParamsFor(UnitAbility.Spiky, fr.FindConfig<UnitConfig>(unit.ConfigId));
        if (config == null) return;

        var reflected = Mathf.RoundToInt(amount * config.spikyReflect);
        if (reflected <= 0) return;

        SimLog.Log(LogCategory.Ability,
            $"Шипастый {SimLog.Name(unit)} возвращает {reflected} урона ({config.spikyReflect:P0} от {amount}) {SimLog.Name(attacker)}");

        s.DamageRequests.Enqueue(new DamageRequest {
            SourceEntityId = unit.Id,
            TargetEntityId = attacker.Id,
            Amount = reflected,
            Source = DamageSource.Reflect,
            HitPoint = attacker.Position,
            Side = AffectSide.Enemies,
        });
    }

    /** Крепкий панцирь: после N полученных ударов снимает все отрицательные эффекты. */
    private void TryCarapace(Simulation s, Frame fr, DamageRequest request, UnitState unit) {
        if (request.Source is not (DamageSource.Melee or DamageSource.Projectile or DamageSource.Spell)) return;
        if (!unit.Abilities.Has(UnitAbility.Carapace)) return;

        var config = unit.Abilities.ParamsFor(UnitAbility.Carapace, fr.FindConfig<UnitConfig>(unit.ConfigId));
        if (config == null) return;

        unit.Abilities.CarapaceHitCount++;
        if (unit.Abilities.CarapaceHitCount < Mathf.Max(1, config.carapaceHits)) {
            SimLog.Log(LogCategory.Ability,
                $"Панцирь {SimLog.Name(unit)}: удар {unit.Abilities.CarapaceHitCount}/{config.carapaceHits}");
            return;
        }

        unit.Abilities.CarapaceHitCount = 0;
        _removed.Clear();
        unit.Statuses.RemoveWhere(spec => spec.IsNegative, _removed);
        SimLog.Log(LogCategory.Ability,
            $"Панцирь {SimLog.Name(unit)}: сброшено отрицательных эффектов: {_removed.Count}");
        PublishRemoved(s, unit.Id);
    }

    private void PublishRemoved(Simulation s, int entityId) {
        for (var i = 0; i < _removed.Count; i++) {
            s.Events.Publish(new UnitEvent.StatusRemoved(entityId, _removed[i].Type, _removed[i].Id));
        }

        _removed.Clear();
    }
}
