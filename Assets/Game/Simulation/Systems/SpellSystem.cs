using System;
using System.Collections.Generic;
using UnityEngine;

/**
 * Owns the spell lifecycle: spawning (from requests and periodic triggers), movement, scaling,
 * periodic damage/statuses, explosion on expiry and removal.
 */
public sealed class SpellSystem : ISystem {
    private sealed class TriggerRuntime {
        public readonly int[] NextTicks;
        public readonly float[] Distances;
        public readonly Vector2[] LastPositions;

        public TriggerRuntime(int count) {
            NextTicks = new int[count];
            Distances = new float[count];
            LastPositions = new Vector2[count];
        }
    }

    private readonly Dictionary<int, TriggerRuntime> _triggers = new();
    private readonly List<int> _removeBuffer = new();

    public void Run(Simulation s, Frame fr) {
        ProcessSpawnRequests(s, fr);
        TickSpells(s, fr);
        TickTriggers(s, fr);
        RemoveExpired(s, fr);
    }

    private void ProcessSpawnRequests(Simulation s, Frame fr) {
        while (s.SpellSpawnRequests.Count > 0) {
            var request = s.SpellSpawnRequests.Dequeue();
            Spawn(s, fr, request);
        }
    }

    private void Spawn(Simulation s, Frame fr, SpellSpawnRequest request) {
        var config = fr.FindConfig<SpellConfig>(request.SpellConfigId);
        if (config == null) return;

        var direction = request.Direction;
        if (direction.sqrMagnitude <= 0.0001f) {
            direction = Vector2.right;
        }

        if (config.movement == SpellMovementMode.Independent && config.mirrorDirectionForTeam &&
            request.Team == Team.Right) {
            direction.x = -direction.x;
        }

        var durationTicks = config.duration > 0f ? SpellUtility.SecondsToTicks(config.duration) : 0;
        var casterOffset = Vector2.zero;
        if (config.movement == SpellMovementMode.FollowCaster &&
            fr.TryGetEntityPosition(request.SourceEntityId, out var casterPosition)) {
            casterOffset = request.Position - casterPosition;
        }

        var state = new SpellState {
            Id = fr.GenerateEntityId(),
            ConfigId = config.id,
            Team = request.Team,
            SourceEntityId = request.SourceEntityId,
            InitialTargetEntityId = request.InitialTargetEntityId,
            Position = request.Position,
            Direction = direction.normalized,
            CasterOffset = casterOffset,
            Speed = config.speed,
            Radius = config.radius,
            Scale = 1f,
            SpawnTick = fr.Tick,
            ExpireTick = fr.Tick + Math.Max(durationTicks, 1),
            NextDamageTick = fr.Tick + SpellUtility.SecondsToTicks(config.damagePeriodSeconds),
            NextStatusTick = fr.Tick + SpellUtility.SecondsToTicks(config.statusPeriodSeconds),
            NextHealTick = fr.Tick + SpellUtility.SecondsToTicks(config.healPeriodSeconds),
        };

        fr.AddSpell(state);
        SimLog.Log(LogCategory.Spell,
            $"Спелл {config.name}#{state.Id} ({request.Team}) от {SimLog.Name(request.SourceEntityId)} в {request.Position}");
        ApplyStatuses(s, fr, state, config.statusOnStart);
    }

    private void TickSpells(Simulation s, Frame fr) {
        foreach (var pair in fr.Spells) {
            var spell = pair.Value;
            var config = fr.FindConfig<SpellConfig>(spell.ConfigId);
            if (config == null) continue;

            Move(fr, spell, config);
            UpdateScale(fr, spell, config);

            if (config.damagePerPeriod > 0) {
                var period = Mathf.Max(1, SpellUtility.SecondsToTicks(config.damagePeriodSeconds));
                while (fr.Tick >= spell.NextDamageTick) {
                    DealDamage(s, fr, spell, config.damagePerPeriod, config.damageSide, null,
                        spell.Radius * spell.Scale);
                    spell.NextDamageTick += period;
                }
            }

            if (config.healPerPeriod > 0) {
                var period = Mathf.Max(1, SpellUtility.SecondsToTicks(config.healPeriodSeconds));
                while (fr.Tick >= spell.NextHealTick) {
                    Heal(fr, spell, config.healPerPeriod, config.healSide, spell.Radius * spell.Scale);
                    spell.NextHealTick += period;
                }
            }

            if (config.statusPerPeriod != null && config.statusPerPeriod.Length > 0) {
                var period = Mathf.Max(1, SpellUtility.SecondsToTicks(config.statusPeriodSeconds));
                while (fr.Tick >= spell.NextStatusTick) {
                    ApplyStatuses(s, fr, spell, config.statusPerPeriod);
                    spell.NextStatusTick += period;
                }
            }
        }
    }

    private void Move(Frame fr, SpellState spell, SpellConfig config) {
        switch (config.movement) {
            case SpellMovementMode.FollowCaster:
                if (spell.SourceEntityId != 0 &&
                    fr.TryGetEntityPosition(spell.SourceEntityId, out var casterPosition)) {
                    spell.Position = casterPosition.Offset(spell.CasterOffset);
                }

                break;
            case SpellMovementMode.FollowTarget:
                if (spell.InitialTargetEntityId != 0 &&
                    fr.TryGetEntityPosition(spell.InitialTargetEntityId, out var targetPosition)) {
                    spell.Position = targetPosition;
                }

                break;
            case SpellMovementMode.Independent:
                spell.Position += spell.Direction * (spell.Speed * fr.DeltaTime);
                break;
        }
    }

    private void UpdateScale(Frame fr, SpellState spell, SpellConfig config) {
        if (config.scaleCurve == null) {
            spell.Scale = 1f;
            return;
        }

        var lifetime = spell.ExpireTick - spell.SpawnTick;
        var t = Mathf.Clamp01((fr.Tick - spell.SpawnTick) / (float)lifetime);
        spell.Scale = Mathf.Max(0f, config.scaleCurve.Evaluate(t));
    }

    /** Лечение юнитов в радиусе (зона/аура лечения). */
    private static void Heal(Frame fr, SpellState spell, int amount, AffectSide side, float radius) {
        if (amount <= 0) return;
        radius = Mathf.Max(0.0001f, radius);

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.Health >= unit.MaxHealth) continue;
            if (!AffectSideUtility.Allows(side, spell.Team, unit.Team)) continue;
            if ((unit.Position - spell.Position).sqrMagnitude > radius * radius) continue;

            HealUtility.Heal(fr, unit, amount, spell.SourceEntityId);
        }
    }

    private void DealDamage(
        Simulation s,
        Frame fr,
        SpellState spell,
        int amount,
        AffectSide side,
        StatusOnHit[] statuses,
        float radius
    ) {
        if (amount <= 0) return;

        radius = Mathf.Max(0.0001f, radius);

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;
            if (!AffectSideUtility.Allows(side, spell.Team, unit.Team)) continue;

            var delta = unit.Position - spell.Position;
            if (delta.sqrMagnitude > radius * radius) continue;

            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = spell.SourceEntityId,
                TargetEntityId = unit.Id,
                Amount = amount,
                Source = DamageSource.Spell,
                HitPoint = unit.Position,
                OnHit = statuses,
                Side = side,
            });
        }

        foreach (var pair in fr.Bases) {
            var baseState = pair.Value;
            if (!AffectSideUtility.Allows(side, spell.Team, baseState.Team)) continue;
            if (baseState.Health <= 0) continue;

            var baseConfig = fr.FindConfig<BaseConfig>(baseState.ConfigId);
            if (baseConfig == null) continue;

            // База — круг: ближайшая точка на окружности (или центр, если спелл внутри круга)
            var baseRadius = BaseBoundsUtility.GetRadius(baseConfig);
            if (baseState.Position.FlatSqrDistanceTo(spell.Position) > (radius + baseRadius) * (radius + baseRadius)) continue;
            var closest = CircleUtility.ClosestPointOnCircle(baseState.Position, baseRadius, spell.Position);

            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = spell.SourceEntityId,
                TargetEntityId = baseState.Id,
                Amount = amount,
                Source = DamageSource.Spell,
                HitPoint = closest,
                Side = side,
            });
        }
    }

    private void ApplyStatuses(Simulation s, Frame fr, SpellState spell, StatusOnHit[] statuses) {
        if (statuses == null) return;

        var radius = Mathf.Max(0.0001f, spell.Radius * spell.Scale);

        for (var i = 0; i < statuses.Length; i++) {
            var entry = statuses[i];
            if (entry.status == null) continue;

            var spec = entry.status.ToSpec(entry.durationTicks);

            foreach (var pair in fr.Units) {
                var unit = pair.Value;
                if (!unit.IsAlive) continue;
                if (!AffectSideUtility.Allows(spec.Side, spell.Team, unit.Team)) continue;

                var delta = unit.Position - spell.Position;
                if (delta.sqrMagnitude > radius * radius) continue;

                s.StatusRequests.Enqueue(new StatusRequest {
                    SourceEntityId = spell.SourceEntityId,
                    TargetEntityId = unit.Id,
                    Spec = spec,
                });
            }
        }
    }

    private void TickTriggers(Simulation s, Frame fr) {
        PruneTriggers(fr);

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;

            TickEntityTriggers(s, fr, unit.Id, config.spellTriggers, unit.Team, unit.Position,
                unit.Direction == UnitDirection.Right ? Vector2.right : Vector2.left);
        }

        foreach (var pair in fr.Projectiles) {
            var projectile = pair.Value;
            var config = fr.FindConfig<ProjectileConfig>(projectile.ConfigId);
            if (config == null) continue;

            TickEntityTriggers(s, fr, projectile.Id, config.spellTriggers, projectile.Team, projectile.Position,
                projectile.Direction);
        }
    }

    private void TickEntityTriggers(
        Simulation s,
        Frame fr,
        int entityId,
        SpellSpawnTrigger[] triggers,
        Team team,
        Vector2 position,
        Vector2 direction
    ) {
        if (triggers == null || triggers.Length == 0) return;

        if (!_triggers.TryGetValue(entityId, out var runtime) || runtime.NextTicks.Length != triggers.Length) {
            runtime = new TriggerRuntime(triggers.Length);
            for (var i = 0; i < triggers.Length; i++) {
                runtime.NextTicks[i] = fr.Tick + SpellUtility.SecondsToTicks(triggers[i].interval);
                runtime.LastPositions[i] = position;
            }

            _triggers[entityId] = runtime;
        }

        for (var i = 0; i < triggers.Length; i++) {
            var trigger = triggers[i];
            if (trigger.spell == null) continue;

            switch (trigger.type) {
                case SpellTriggerType.EverySeconds:
                    if (fr.Tick < runtime.NextTicks[i]) continue;

                    runtime.NextTicks[i] = fr.Tick + SpellUtility.SecondsToTicks(trigger.interval);
                    Spawn(s, fr, CreateRequest(trigger, team, entityId, position, direction));
                    break;
                case SpellTriggerType.EveryMeters:
                    var interval = Mathf.Max(0.01f, trigger.interval);
                    runtime.Distances[i] += (position - runtime.LastPositions[i]).magnitude;
                    runtime.LastPositions[i] = position;

                    while (runtime.Distances[i] >= interval) {
                        runtime.Distances[i] -= interval;
                        Spawn(s, fr, CreateRequest(trigger, team, entityId, position, direction));
                    }

                    break;
            }
        }
    }

    private void PruneTriggers(Frame fr) {
        if (_triggers.Count == 0) return;

        _removeBuffer.Clear();
        foreach (var pair in _triggers) {
            if (fr.TryFindUnit(pair.Key, out _)) continue;
            if (fr.TryFindProjectile(pair.Key, out _)) continue;
            _removeBuffer.Add(pair.Key);
        }

        for (var i = 0; i < _removeBuffer.Count; i++) {
            _triggers.Remove(_removeBuffer[i]);
        }
    }

    private static SpellSpawnRequest CreateRequest(
        SpellSpawnTrigger trigger,
        Team team,
        int entityId,
        Vector2 position,
        Vector2 direction
    ) {
        return new SpellSpawnRequest {
            Team = team,
            SpellConfigId = trigger.spell.id,
            Position = position,
            Direction = direction,
            SourceEntityId = entityId,
        };
    }

    private void RemoveExpired(Simulation s, Frame fr) {
        _removeBuffer.Clear();

        foreach (var pair in fr.Spells) {
            var spell = pair.Value;
            if (fr.Tick < spell.ExpireTick) continue;

            var config = fr.FindConfig<SpellConfig>(spell.ConfigId);
            if (config != null && config.explodeOnExpire) {
                var radius = config.explosionRadius > 0f ? config.explosionRadius : spell.Radius * spell.Scale;

                SimLog.Log(LogCategory.Spell, $"Спелл {config.name}#{spell.Id} взрывается, r={radius}, урон {config.explosionDamage}");
                s.Events.Publish(new SpellEvent.Exploded(spell.Id, spell.Position, radius));

                if (config.explosionDamage > 0) {
                    DealDamage(s, fr, spell, config.explosionDamage, config.explosionSide,
                        config.explosionStatuses, radius);
                }
            }

            _removeBuffer.Add(spell.Id);
        }

        for (var i = 0; i < _removeBuffer.Count; i++) {
            fr.RemoveSpell(_removeBuffer[i]);
        }
    }
}