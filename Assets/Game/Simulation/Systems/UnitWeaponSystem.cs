using UnityEngine;

public sealed class UnitWeaponSystem : ISystem {
    public const float CritMultiplier = 2f;

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);

            // 1. Выполнить уже начатую атаку
            if (unit.Attack.ExecuteTick > 0 && fr.Tick >= unit.Attack.ExecuteTick) {
                var attackTargetId = ResolveAttackTarget(fr, unit);
                var isCrit = ExecuteAttack(s, fr, unit, config, attackTargetId);
                unit.Attack.ExecuteTick = 0;
                unit.Attack.OverrideTargetId = 0;
                s.Events.Publish(new UnitEvent.AttackExecuted(unit.Id, attackTargetId, isCrit));

                // Предсмертный удар: последняя атака совершена — юнит умирает
                if (unit.Abilities.DyingStrikeActive) {
                    unit.Abilities.DyingStrikeActive = false;
                    unit.Health = 0;
                    SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} совершил последнюю атаку (Предсмертный удар) и умирает");
                }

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
                    unit.Attack.RecoveryTick = fr.Tick + ScaleTicks(attack.value, unit);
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
            // Юнит идёт к трупу ради способности - не атакует его
            if (unit.InteractionCorpseId != 0 && unit.TargetEntityId == unit.InteractionCorpseId) continue;
            if (!fr.TryGetEntityPositionAndTeam(unit.TargetEntityId, out var targetPosition, out _)) {
                unit.TargetEntityId = 0;
                continue;
            }

            // Запоминаем центр коллайдера цели (по нему же целятся снаряды)
            AimUtility.TryGetAimPosition(fr, unit.TargetEntityId, out var aimPosition);
            unit.LastTargetPosition = aimPosition;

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

            // Замешательство: вместо цели атакуем случайного врага в радиусе атаки
            unit.Attack.OverrideTargetId = 0;
            if (unit.Statuses.ConfusionChance > 0f &&
                SimRandom.Chance(fr.Tick, unit.Id, RandomSalt.Confusion, unit.Statuses.ConfusionChance)) {
                var range = attackType == AttackType.StandingMelee ? config.attackRangeMelee : config.attackRangeRanged;
                unit.Attack.OverrideTargetId = FindRandomEnemyInRange(fr, unit, range);
                SimLog.Log(LogCategory.Status,
                    $"{SimLog.Name(unit)} в замешательстве: атакует {SimLog.Name(unit.Attack.OverrideTargetId)} вместо {SimLog.Name(unit.TargetEntityId)}");
            }

            // Начинаем атаку
            unit.Attack.ExecuteTick = fr.Tick + ScaleTicks(attackTicks[unit.Attack.AttackIndex].value, unit);
            unit.Attack.AttackType = attackType;
            unit.Attack.TargetEntityId = unit.TargetEntityId;
            SimLog.Log(LogCategory.Attack,
                $"{SimLog.Name(unit)} начинает {attackType} по {SimLog.Name(unit.TargetEntityId)}, удар через {unit.Attack.ExecuteTick - fr.Tick} тиков" +
                $" (скорость атаки x{unit.Stats.Get(StatType.AttackSpeed):0.##})");
            s.Events.Publish(new UnitEvent.AttackStarted(unit.Id, attackType));
        }
    }

    /** Тики атаки с учётом стата AttackSpeed (больше скорость - меньше тиков). */
    private static int ScaleTicks(int ticks, UnitState unit) {
        if (ticks <= 0) return ticks;
        var speed = Mathf.Max(0.05f, unit.Stats.Get(StatType.AttackSpeed));
        return Mathf.Max(1, Mathf.RoundToInt(ticks / speed));
    }

    private static int ResolveAttackTarget(Frame fr, UnitState unit) {
        var overrideId = unit.Attack.OverrideTargetId;
        if (overrideId != 0 && fr.TryFindUnit(overrideId, out var overrideUnit) && overrideUnit.IsAlive) {
            return overrideId;
        }

        // Удар уходит в цель, по которой атака начиналась (если она ещё существует)
        var startedTarget = unit.Attack.TargetEntityId;
        if (startedTarget != 0 && startedTarget != unit.InteractionCorpseId && fr.IsAlive(startedTarget)) {
            return startedTarget;
        }

        return unit.TargetEntityId == unit.InteractionCorpseId ? startedTarget : unit.TargetEntityId;
    }

    /** Случайный (детерминированно) видимый враг в радиусе атаки, 0 - нет. */
    private static int FindRandomEnemyInRange(Frame fr, UnitState unit, float range) {
        var count = 0;
        foreach (var pair in fr.Units) {
            if (IsConfusionCandidate(fr, unit, pair.Value, range)) count++;
        }

        if (count == 0) return 0;

        var pick = SimRandom.Range(fr.Tick, unit.Id, RandomSalt.ConfusionTarget, count);
        foreach (var pair in fr.Units) {
            if (!IsConfusionCandidate(fr, unit, pair.Value, range)) continue;
            if (pick-- == 0) return pair.Key;
        }

        return 0;
    }

    private static bool IsConfusionCandidate(Frame fr, UnitState unit, UnitState other, float range) {
        if (other == unit || !other.IsAlive || other.Team == unit.Team) return false;
        if (other.Abilities.IsInvisible(fr.Tick)) return false;
        return fr.IsInRange(unit.Position, other, range);
    }

    /**
     * Урон атаки: стат Damage (с модификаторами), крит (базовый шанс, Тяжёлый удар, Засада), Хаотичный.
     * Бонусы против конкретной цели (Охотник, Палач) считаются при попадании в DamageSystem.
     */
    private static float ComputeAttackDamage(Frame fr, UnitState unit, UnitConfig config, out bool crit, out bool unavoidable) {
        var abilities = unit.Abilities;
        var damage = unit.Stats.Get(StatType.Damage);
        crit = false;
        unavoidable = false;

        var baseDamage = damage;
        var chance = 0f;

        if (abilities.Has(UnitAbility.Ambush) && !abilities.AmbushUsed) {
            abilities.AmbushUsed = true;
            crit = true;
            unavoidable = true;
            SimLog.Log(LogCategory.Ability, $"Засада {SimLog.Name(unit)}: первая атака - крит и неотразимая");
        } else {
            chance = unit.Stats.Get(StatType.CritChance);
            if (abilities.Has(UnitAbility.HeavyHitter)) chance += abilities.HeavyHitterBonus;
            crit = SimRandom.Chance(fr.Tick, unit.Id, RandomSalt.Crit, chance);
        }

        if (abilities.Has(UnitAbility.HeavyHitter)) {
            var heavy = abilities.ParamsFor(UnitAbility.HeavyHitter, config);
            abilities.HeavyHitterBonus = crit ? 0f : abilities.HeavyHitterBonus + heavy.heavyHitterCritPerHit;
            SimLog.Log(LogCategory.Ability,
                $"Тяжёлый удар {SimLog.Name(unit)}: шанс крита был {chance:P0}, {(crit ? "крит - бонус сброшен" : $"бонус теперь +{abilities.HeavyHitterBonus:P0}")}");
        }

        if (crit) damage *= CritMultiplier;

        var chaoticMultiplier = 1f;
        if (abilities.Has(UnitAbility.Chaotic)) {
            var chaotic = abilities.ParamsFor(UnitAbility.Chaotic, config);
            chaoticMultiplier = Mathf.Lerp(chaotic.chaoticMin, chaotic.chaoticMax,
                SimRandom.Value(fr.Tick, unit.Id, RandomSalt.Chaotic));
            damage *= chaoticMultiplier;
        }

        SimLog.Log(LogCategory.Attack,
            $"{SimLog.Name(unit)} урон атаки: база {baseDamage:0.#}{(crit ? " x2 крит" : "")}" +
            $"{(abilities.Has(UnitAbility.Chaotic) ? $" x{chaoticMultiplier:0.##} хаос" : "")} = {damage:0.#}");

        return Mathf.Max(0f, damage);
    }

    private bool ExecuteAttack(
        Simulation s,
        Frame fr,
        UnitState unit,
        UnitConfig config,
        int targetEntityId
    ) {
        var damage = ComputeAttackDamage(fr, unit, config, out var isCrit, out var unavoidable);

        // Целимся в центр коллайдера цели, а не в точку на земле
        AimUtility.TryGetAimPosition(fr, targetEntityId, out var targetPosition);
        if (targetPosition.x == 0f && targetPosition.y == 0f)
            targetPosition = unit.LastTargetPosition;
        if (unit.Attack.AttackType == AttackType.WalkingRanged || unit.Attack.AttackType == AttackType.StandingRanged) {
            // Точка вылета: x спрайта — смещение по земле, y спрайта — высота
            var muzzle = UnitColliderUtility.ToWorldPosition(
                config.projectilePosition,
                unit.Position,
                UnitColliderUtility.IsMirrored(unit.Direction));
            var projectilePosition = muzzle.Flat;

            var projConfig = fr.FindConfig<ProjectileConfig>(config.projectileId);
            var direction = (targetPosition.Flat - projectilePosition).normalized;
            var speed = projConfig.speed;
            var verticalVelocity = 0f;

            if (projConfig.type == ProjectileType.Ballistic) {
                var targetVelocity = BallisticsUtility.ResolveTargetVelocity(fr, targetEntityId);
                var targetHeight = targetPosition.height;
                var planeVelocity = BallisticsUtility.CalculateAimedBallisticVelocity(
                    projectilePosition,
                    muzzle.height,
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

            if (projConfig.type != ProjectileType.Ballistic) {
                // Прямой снаряд снижается/поднимается к центру цели
                verticalVelocity = AimUtility.LinearVerticalVelocity(muzzle, targetPosition, speed);
            }

            var state = new ProjectileState {
                Id = fr.GenerateEntityId(),
                ConfigId = projConfig.id,
                Team = unit.Team,
                SourceEntityId = unit.Id,
                TargetEntityId = targetEntityId,
                Damage = damage,
                Unavoidable = unavoidable,
                Position = muzzle,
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
                TargetEntityId = targetEntityId,
                Amount = Mathf.RoundToInt(damage),
                Source = DamageSource.Melee,
                HitPoint = targetPosition,
                OnHit = config.statusOnHit,
                Side = AffectSide.Enemies,
                Unavoidable = unavoidable,
            });
        }

        return isCrit;
    }
}