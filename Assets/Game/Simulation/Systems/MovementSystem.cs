using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class MovementSystem : ISystem {
    private const float StopRange = 0.1f;

    private struct MovementContext {
        public float radii;
        public Vector2 startPosition;
        public Vector2? resolvedPosition;
    }

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        var dt = fr.DeltaTime; // движение свободное, по 2D-плоскости, без привязки к клеткам
        var sortedIds = new List<int>(fr.Units.Values.Where(u => u.IsAlive).Select(u => u.Id));
        sortedIds.Sort();

        var map = new Dictionary<int, MovementContext>(sortedIds.Count);
        for (var i = 0; i < sortedIds.Count; i++) {
            var id = sortedIds[i];
            var state = fr.Units[id];
            var config = fr.FindConfig<UnitConfig>(state.ConfigId);
            var context = new MovementContext {
                radii = config.movementCenter.x,
                startPosition = state.Position,
                resolvedPosition = null
            };

            var speed = state.Stats.Get(StatType.MoveSpeed);
            var targetPosition = ResolveWalkTarget(fr, state);
            var desired = CalculateDesiredPosition(state.Position, targetPosition, speed, dt, StopRange);
            var direction = UnitColliderUtility.ResolveDirection(state.Direction, desired.x - state.Position.x);
            state.Direction = direction;
            map[id] = context;
        }

        for (var i = 0; i < sortedIds.Count; i++) {
            var id = sortedIds[i];
            var state = fr.Units[id];
            var config = fr.FindConfig<UnitConfig>(state.ConfigId);

            var context = map[id];

            // Отбрасывание: юнит летит по инерции и сам не ходит
            if (state.KnockbackTicks > 0) {
                state.KnockbackTicks--;
                state.Position = state.Position.WithFlat(ClampToField(fr, state.Position.Flat + state.KnockbackVelocity));
                state.IsMoving = false;
                context.resolvedPosition = state.Position;
                map[id] = context;
                continue;
            }

            var speed = state.Stats.Get(StatType.MoveSpeed);
            var targetPosition = ResolveWalkTarget(fr, state);
            var desired = CalculateDesiredPosition(state.Position, targetPosition, speed, dt, StopRange);
            // Запоминаем гору трупов, перекрывающую путь: юнит должен её сломать
            var blockingCorpseId = FindBlockingCorpseMountain(fr, state, desired, context);
            // Гора, к которой юнит идёт ради способности, - не препятствие для атаки, а цель
            if (blockingCorpseId == state.InteractionCorpseId) blockingCorpseId = 0;

            if (CheckAttacking(fr, state, config)) {
                var move = desired;
                if (!CanMoveTo(fr, state.Team, id, desired, context, sortedIds, map)) {
                    // Путь перекрыт юнитом спереди — пробуем обойти препятствие боком
                    move = FindAvoidancePosition(fr, state.Team, id, state.Position.Flat, desired, context, sortedIds, map);
                }

                if (CanMoveTo(fr, state.Team, id, move, context, sortedIds, map)) {
                    state.IsMoving = (move - state.Position.Flat).sqrMagnitude > 0.000001f;
                    state.Position = state.Position.WithFlat(move);
                    if (state.IsMoving) {
                        state.BlockedCorpseId = 0;
                    }
                } else {
                    state.IsMoving = false;
                    if (blockingCorpseId != 0) {
                        state.BlockedCorpseId = blockingCorpseId;
                    }
                }
            } else {
                state.IsMoving = false;
                if (blockingCorpseId != 0) {
                    state.BlockedCorpseId = blockingCorpseId;
                }
            }

            context.resolvedPosition = state.Position;
        }

        ResolveSeparation(fr, sortedIds);
    }

    private static readonly float[] AvoidanceAngles = { 35f, -35f, 70f, -70f, 105f, -105f };

    /**
     * Когда прямое движение заблокировано, ищем ближайшее свободное боковое направление:
     * поворачиваем шаг на увеличивающиеся углы в стороны, пока не найдём проходимый.
     */
    private static Vector2 FindAvoidancePosition(
        Frame frame,
        Team unitTeam,
        int unitId,
        Vector2 startPosition,
        Vector2 desiredPosition,
        MovementContext context,
        List<int> sortedIds,
        Dictionary<int, MovementContext> map
    ) {
        var step = desiredPosition - startPosition;
        if (step.sqrMagnitude <= 0.000001f) {
            return startPosition;
        }

        // Чётные юниты сначала пробуют одну сторону, нечётные — другую,
        // чтобы колонна расходилась равномерно
        var side = unitId % 2 == 0 ? 1f : -1f;

        for (var i = 0; i < AvoidanceAngles.Length; i++) {
            var angle = AvoidanceAngles[i] * side;
            if (i % 2 == 1) {
                angle = -angle; // чередуем стороны: 35, -35, 70, -70...
            }

            var rad = angle * Mathf.Deg2Rad;
            var cos = Mathf.Cos(rad);
            var sin = Mathf.Sin(rad);
            var rotated = new Vector2(step.x * cos - step.y * sin, step.x * sin + step.y * cos);
            var candidate = startPosition + rotated;

            if (CanMoveTo(frame, unitTeam, unitId, candidate, context, sortedIds, map)) {
                return candidate;
            }
        }

        return startPosition;
    }

    /**
     * После окончания Fear/Charm юнит может оказаться внутри других юнитов.
     * Пока пересечение не разрешено, он выталкивается из ближайшего соседа.
     */
    private static void ResolveSeparation(Frame fr, List<int> sortedIds) {
        for (var i = 0; i < sortedIds.Count; i++) {
            var unit = fr.Units[sortedIds[i]];
            if (!unit.NeedsSeparation) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            var radius = config.movementCenter.x;

            var overlapFound = false;
            var push = Vector2.zero;

            for (var j = 0; j < sortedIds.Count; j++) {
                if (j == i) continue;
                var other = fr.Units[sortedIds[j]];
                if (other.Statuses.Feared || other.Abilities.IsInvisible(fr.Tick)) continue;

                var otherConfig = fr.FindConfig<UnitConfig>(other.ConfigId);
                var otherRadius = otherConfig.movementCenter.x;

                var minDistance = radius + otherRadius;
                var delta = unit.Position.Flat - other.Position.Flat;
                var distance = delta.magnitude;
                if (distance >= minDistance) continue;

                overlapFound = true;

                if (distance < 0.0001f) {
                    // Полное совпадение позиций - толкаем в сторону от базы противника
                    push += new Vector2(unit.Team == Team.Left ? -1f : 1f, 0.5f) * minDistance;
                    continue;
                }

                push += delta / distance * (minDistance - distance);
            }

            if (overlapFound) {
                unit.Position += push;
                unit.IsMoving = true;
            } else {
                unit.NeedsSeparation = false;
            }
        }
    }

    /** Отброшенный юнит не вылетает за поле: по X — границы сетки, по Y — между базами. */
    private static Vector2 ClampToField(Frame fr, Vector2 position) {
        var bounds = fr.Grid.GetWorldBounds();
        var minY = bounds.yMin;
        var maxY = bounds.yMax;
        foreach (var pair in fr.Bases) {
            minY = Mathf.Min(minY, pair.Value.Position.y);
            maxY = Mathf.Max(maxY, pair.Value.Position.y);
        }

        return new Vector2(Mathf.Clamp(position.x, bounds.xMin, bounds.xMax), Mathf.Clamp(position.y, minY, maxY));
    }

    /**
     * Куда юнит идёт: обычный юнит - к вражеской базе (Charm уже подменил Team, так что
     * очарованный идёт к базе своих бывших союзников), испуганный - убегает к своей.
     */
    private static Vector2 ResolveWalkTarget(Frame fr, UnitState unit) {
        // Очарованный уже имеет вражескую Team, но "своя" база для побега - исходная
        var homeTeam = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
        if (unit.Statuses.Feared && fr.TryFindBaseByTeam(homeTeam, out var ownBase)) {
            return ownBase.Position;
        }

        return fr.TryGetEntityPosition(unit.TargetEntityId, out var targetPosition) ? targetPosition : fr.GetEnemyBasePosition(unit);
    }

    private static bool CheckAttacking(Frame fr, UnitState unit, UnitConfig config) {
        // Испуганный юнит не останавливается на атаку - он бежит
        if (unit.Statuses.Feared) return true;
        if (unit.Statuses.BlocksMovement) return false;

        if (unit.Attack.IsAttacking(fr)) {
            if (unit.Attack.AttackType == AttackType.WalkingRanged && config.canAttackWhileWalking)
                return true;

            return false;
        }

        return true;
    }

    private static bool CanMoveTo(
        Frame frame,
        Team unitTeam,
        int unitId,
        Vector2 desiredPosition,
        MovementContext context,
        List<int> sortedIds,
        Dictionary<int, MovementContext> map
    ) {
        if (IsBlockedByEnemyBase(frame, unitTeam, context.startPosition, desiredPosition, context.radii)) {
            return false;
        }

        if (IsBlockedBySpell(frame, context.startPosition, desiredPosition, context.radii)) {
            return false;
        }

        if (IsBlockedByCorpseMountain(frame, context.startPosition, desiredPosition, context.radii)) {
            return false;
        }

        var movementDirection = desiredPosition - context.startPosition;
        var hasMovement = movementDirection.sqrMagnitude > 0.00001f;
        var radius = context.radii;
        var self = frame.Units[unitId];
        var selfInvisible = self.Abilities.IsInvisible(frame.Tick);

        // Fear позволяет проходить сквозь юнитов (в обе стороны)
        var selfFeared = self.Statuses.Feared;

        for (var i = 0; i < sortedIds.Count; i++) {
            var otherId = sortedIds[i];
            if (otherId == unitId) {
                continue;
            }

            // Невидимость позволяет проходить сквозь юнитов в обе стороны
            var other = frame.Units[otherId];
            if (selfInvisible || selfFeared || other.Abilities.IsInvisible(frame.Tick) || other.Statuses.Feared) {
                continue;
            }

            var otherPosition = map[otherId].resolvedPosition ?? map[otherId].startPosition;

            if (hasMovement) {
                var toOther = otherPosition - context.startPosition;
                if (Vector2.Dot(movementDirection, toOther) <= 0f) {
                    continue;
                }
            }

            var otherRadius = map[otherId].radii;
            var minDistance = radius + otherRadius;
            if ((desiredPosition - otherPosition).sqrMagnitude < minDistance * minDistance) {
                return false;
            }
        }

        return true;
    }

    private static bool IsBlockedByEnemyBase(
        Frame frame,
        Team unitTeam,
        Vector2 currentPosition,
        Vector2 desiredPosition,
        float unitRadius
    ) {
        foreach (var pair in frame.Bases) {
            var baseState = pair.Value;
            if (baseState.Team == unitTeam) {
                continue;
            }

            var baseConfig = frame.FindConfig<BaseConfig>(baseState.ConfigId);
            var radius = BaseBoundsUtility.GetRadius(baseConfig) + unitRadius;
            if (CircleUtility.SegmentIntersectsCircle(currentPosition, desiredPosition, baseState.Position, radius)) {
                return true;
            }
        }

        return false;
    }

    /**
     * Возвращает id горы трупов, перекрывающей путь юнита (или 0). Индентичен проверке
     * блокировки в CanMoveTo, но не отменяет движение — цель ставит TargetSystem.
     */
    private static int FindBlockingCorpseMountain(Frame frame, UnitState state, Vector2 desired, MovementContext context) {
        foreach (var pair in frame.Corpses) {
            var corpse = pair.Value;
            if (!corpse.IsMountain || corpse.Health <= 0) continue;

            var config = frame.FindConfig<CorpseConfig>(corpse.ConfigId);
            var pileRadius = config != null ? config.RadiusFor(corpse.Tier) : 1f;
            var minDistance = pileRadius + context.radii;
            if (minDistance <= 0f) continue;

            // Юнит уже внутри горы — она не считается препятствием, он выходит
            if (state.Position.FlatSqrDistanceTo(corpse.Position) <= minDistance * minDistance) continue;

            if (CircleUtility.SegmentIntersectsCircle(state.Position, desired, corpse.Position.Flat, minDistance)) {
                return corpse.Id;
            }
        }

        return 0;
    }

    private static bool IsBlockedByCorpseMountain(
        Frame frame, Vector2 currentPosition, Vector2 desiredPosition, float radius
    ) {
        foreach (var pair in frame.Corpses) {
            var corpse = pair.Value;
            if (!corpse.IsMountain || corpse.Health <= 0) continue;

            var config = frame.FindConfig<CorpseConfig>(corpse.ConfigId);
            var pileRadius = config != null ? config.RadiusFor(corpse.Tier) : 1f;
            var minDistance = pileRadius + radius;
            if (minDistance <= 0f) continue;

            // Юнит уже внутри горы — не запираем, даём выйти
            if ((currentPosition - corpse.Position.Flat).sqrMagnitude <= minDistance * minDistance) continue;

            if (CircleUtility.SegmentIntersectsCircle(currentPosition, desiredPosition, corpse.Position.Flat, minDistance)) {
                return true;
            }
        }

        return false;
    }

    private static bool IsBlockedBySpell(Frame frame, Vector2 currentPosition, Vector2 desiredPosition, float radius) {
        foreach (var pair in frame.Spells) {
            var spell = pair.Value;
            var config = frame.FindConfig<SpellConfig>(spell.ConfigId);
            if (config == null || !config.blockMovement) continue;

            var spellRadius = Mathf.Max(0f, spell.Radius * spell.Scale);
            var minDistance = spellRadius + radius;
            if (minDistance <= 0f) continue;

            // Юнит уже внутри зоны (или у самого её края) — не запираем его, даём выйти
            if ((currentPosition - spell.Position.Flat).sqrMagnitude <= minDistance * minDistance) continue;

            // Блокируем, только если путь задевает круг спелла (учитывая радиус юнита)
            if (CircleUtility.SegmentIntersectsCircle(currentPosition, desiredPosition, spell.Position.Flat, minDistance)) {
                return true;
            }
        }

        return false;
    }

    private static Vector2 CalculateDesiredPosition(
        Vector2 origin, Vector2 destination, float speed, float dt, float stopRange
    ) {
        var dst = destination;
        var delta = dst - origin;
        var distance = delta.magnitude;

        if (distance <= stopRange) {
            return origin;
        }

        var step = speed * dt;
        if (step >= distance - stopRange) {
            return dst - (delta / distance) * stopRange;
        }

        return origin + (delta / distance) * step;
    }
}