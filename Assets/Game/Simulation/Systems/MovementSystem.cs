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
        var dt = fr.DeltaTime;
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
            var targetPosition = fr.GetEnemyBasePosition(state);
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
            var speed = state.Stats.Get(StatType.MoveSpeed);
            var targetPosition = fr.GetEnemyBasePosition(state);
            var desired = CalculateDesiredPosition(state.Position, targetPosition, speed, dt, StopRange);
            if (CheckAttacking(fr, state, config) && CanMoveTo(fr, state.Team, id, desired, context, sortedIds, map)) {
                state.IsMoving = (desired - state.Position).sqrMagnitude > 0.000001f;
                state.Position = desired;
            } else {
                state.IsMoving = false;
            }

            context.resolvedPosition = state.Position;
        }
    }

    private static bool CheckAttacking(Frame fr, UnitState unit, UnitConfig config) {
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
        if (IsBlockedByEnemyBaseBounds(frame, unitTeam, context.startPosition, desiredPosition, context.radii)) {
            return false;
        }

        if (IsBlockedBySpell(frame, context.startPosition, desiredPosition, context.radii)) {
            return false;
        }

        var movementDirection = desiredPosition - context.startPosition;
        var hasMovement = movementDirection.sqrMagnitude > 0.00001f;
        var radius = context.radii;
        var selfInvisible = frame.Units[unitId].Abilities.IsInvisible(frame.Tick);

        for (var i = 0; i < sortedIds.Count; i++) {
            var otherId = sortedIds[i];
            if (otherId == unitId) {
                continue;
            }

            // Невидимость позволяет проходить сквозь юнитов в обе стороны
            if (selfInvisible || frame.Units[otherId].Abilities.IsInvisible(frame.Tick)) {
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

    private static bool IsBlockedByEnemyBaseBounds(
        Frame frame,
        Team unitTeam,
        Vector2 currentPosition,
        Vector2 desiredPosition,
        float halfWidth
    ) {
        // Test the unit's leading edge (facing the enemy base), not its center,
        // so the body stops at the base bounds instead of walking through them.
        var leadingSign = unitTeam == Team.Left ? 1f : -1f;
        var edgeOffset = new Vector2(leadingSign * halfWidth, 0f);
        var currentEdge = currentPosition + edgeOffset;
        var desiredEdge = desiredPosition + edgeOffset;

        foreach (var pair in frame.Bases) {
            var baseState = pair.Value;
            if (baseState.Team == unitTeam) {
                continue;
            }

            var baseConfig = frame.FindConfig<BaseConfig>(baseState.ConfigId);
            if (BaseBoundsUtility.SegmentIntersects(baseState, baseConfig, currentEdge, desiredEdge)) {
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
            if ((currentPosition - spell.Position).sqrMagnitude <= minDistance * minDistance) continue;

            // Блокируем, только если путь задевает круг спелла (учитывая радиус юнита)
            if (SegmentCircleDistanceSqr(currentPosition, desiredPosition, spell.Position) < minDistance * minDistance) {
                return true;
            }
        }

        return false;
    }

    private static float SegmentCircleDistanceSqr(Vector2 from, Vector2 to, Vector2 center) {
        var segment = to - from;
        var lengthSqr = segment.sqrMagnitude;
        if (lengthSqr <= 0.000001f) {
            return (center - from).sqrMagnitude;
        }

        var t = Mathf.Clamp01(Vector2.Dot(center - from, segment) / lengthSqr);
        var closest = from + segment * t;
        return (center - closest).sqrMagnitude;
    }

    private static Vector2 CalculateDesiredPosition(
        Vector2 origin, Vector2 destination, float speed, float dt, float stopRange
    ) {
        var dst = new Vector2(destination.x, origin.y);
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