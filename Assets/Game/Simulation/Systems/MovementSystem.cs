using System.Collections.Generic;
using UnityEngine;

public sealed class MovementSystem : ISystem {
    private const float StopRange = 0.1f;

    // Данные тика по индексу юнита в отсортированном списке (без словарей и аллокаций)
    private readonly List<int> _ids = new();
    private UnitState[] _units = new UnitState[64];
    private Vector2[] _start = new Vector2[64];
    private float[] _radius = new float[64];
    // Невидимые и испуганные: сквозь них проходят, они проходят сквозь всех
    private bool[] _ghost = new bool[64];

    // Пространственная сетка по позициям начала тика: соседей ищем только в 3x3 ячейках
    private readonly Dictionary<long, List<int>> _buckets = new();
    private readonly Stack<List<int>> _bucketPool = new();
    private float _cellSize = 1f;

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        var dt = fr.DeltaTime; // движение свободное, по 2D-плоскости, без привязки к клеткам

        _ids.Clear();
        foreach (var pair in fr.Units) {
            if (pair.Value.IsAlive) _ids.Add(pair.Key);
        }

        _ids.Sort();
        var count = _ids.Count;
        EnsureCapacity(count);

        var maxRadius = 0f;
        for (var i = 0; i < count; i++) {
            var state = fr.Units[_ids[i]];
            var config = fr.FindConfig<UnitConfig>(state.ConfigId);
            _units[i] = state;
            _start[i] = state.Position.Flat;
            _radius[i] = config.movementCenter.x;
            _ghost[i] = state.Abilities.IsInvisible(fr.Tick) || state.Statuses.Feared;
            maxRadius = Mathf.Max(maxRadius, _radius[i]);

            var speed = state.Stats.Get(StatType.MoveSpeed);
            var targetPosition = ResolveWalkTarget(fr, state);
            var desired = CalculateDesiredPosition(state.Position, targetPosition, speed, dt, ResolveStopRange(fr, state, config));
            state.Direction = UnitColliderUtility.ResolveDirection(state.Direction, desired.x - state.Position.x);
        }

        // Ячейка не меньше максимальной дистанции столкновения: соседи всегда в 3x3
        _cellSize = Mathf.Max(0.5f, maxRadius * 2f);
        BuildBuckets(count);

        for (var i = 0; i < count; i++) {
            var state = _units[i];
            var config = fr.FindConfig<UnitConfig>(state.ConfigId);

            // Отбрасывание: юнит летит по инерции и сам не ходит
            if (state.KnockbackTicks > 0) {
                state.KnockbackTicks--;
                state.Position = state.Position.WithFlat(ClampToField(fr, state.Position.Flat + state.KnockbackVelocity));
                state.IsMoving = false;
                continue;
            }

            var speed = state.Stats.Get(StatType.MoveSpeed);
            var targetPosition = ResolveWalkTarget(fr, state);
            var desired = CalculateDesiredPosition(state.Position, targetPosition, speed, dt, ResolveStopRange(fr, state, config));
            // Запоминаем гору трупов, перекрывающую путь: юнит должен её сломать
            var blockingCorpseId = FindBlockingCorpseMountain(fr, state, desired, _radius[i]);
            // Гора, к которой юнит идёт ради способности, - не препятствие для атаки, а цель
            if (blockingCorpseId == state.InteractionCorpseId) blockingCorpseId = 0;

            if (CheckAttacking(fr, state, config)) {
                var move = desired;
                if (!CanMoveTo(fr, i, desired)) {
                    // Путь перекрыт юнитом спереди — пробуем обойти препятствие боком
                    move = FindAvoidancePosition(fr, i, state.Position.Flat, desired);
                }

                if (CanMoveTo(fr, i, move)) {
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
        }

        ResolveSeparation(fr, _ids);

        for (var i = 0; i < count; i++) _units[i] = null;
    }

    private void EnsureCapacity(int count) {
        if (_units.Length >= count) return;
        var size = Mathf.NextPowerOfTwo(count);
        _units = new UnitState[size];
        _start = new Vector2[size];
        _radius = new float[size];
        _ghost = new bool[size];
    }

    private long CellKey(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

    private void BuildBuckets(int count) {
        foreach (var pair in _buckets) {
            pair.Value.Clear();
            _bucketPool.Push(pair.Value);
        }

        _buckets.Clear();
        for (var i = 0; i < count; i++) {
            var key = CellKey(Mathf.FloorToInt(_start[i].x / _cellSize), Mathf.FloorToInt(_start[i].y / _cellSize));
            if (!_buckets.TryGetValue(key, out var list)) {
                list = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<int>();
                _buckets[key] = list;
            }

            list.Add(i);
        }
    }

    private static readonly float[] AvoidanceAngles = { 35f, -35f, 70f, -70f, 105f, -105f };

    /**
     * Когда прямое движение заблокировано, ищем ближайшее свободное боковое направление:
     * поворачиваем шаг на увеличивающиеся углы в стороны, пока не найдём проходимый.
     */
    private Vector2 FindAvoidancePosition(Frame frame, int index, Vector2 startPosition, Vector2 desiredPosition) {
        var step = desiredPosition - startPosition;
        if (step.sqrMagnitude <= 0.000001f) {
            return startPosition;
        }

        // Скольжение: убираем из шага составляющую в сторону мешающего соседа (до двух соседей).
        // Без этого юниты, идущие в одну точку, сходятся плечом к плечу и замирают: шаг вперёд
        // чуть смещён к соседу, а крупные углы обхода упираются в соседа с другой стороны.
        var slide = step;
        CanMoveTo(frame, index, desiredPosition, out var blocker);
        for (var attempt = 0; attempt < 2 && blocker >= 0; attempt++) {
            var normal = _start[blocker] - startPosition;
            if (normal.sqrMagnitude <= 0.000001f) break;
            normal.Normalize();
            var into = Vector2.Dot(slide, normal);
            if (into <= 0f) break;
            slide -= normal * into;
            if (slide.sqrMagnitude <= 0.000001f) break;

            var candidate = startPosition + slide;
            if (CanMoveTo(frame, index, candidate, out blocker)) {
                return candidate;
            }
        }

        // Чётные юниты сначала пробуют одну сторону, нечётные — другую,
        // чтобы колонна расходилась равномерно
        var side = _ids[index] % 2 == 0 ? 1f : -1f;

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

            if (CanMoveTo(frame, index, candidate)) {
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

    // Запас, чтобы стрелок останавливался чуть внутри дальности, а не на самой границе
    private const float RangedStopMargin = 0.05f;

    /**
     * На каком расстоянии от центра цели остановиться. Дальнобойный не подходит ближе дальности атаки:
     * встаёт, как только цель в радиусе выстрела. Испуганный бежит, а к горе трупов ради способности идёт вплотную.
     */
    private static float ResolveStopRange(Frame fr, UnitState unit, UnitConfig config) {
        if (config.attackType != UnitAttackType.Ranged || config.attackRangeRanged <= 0f) return StopRange;
        if (unit.Statuses.Feared || unit.TargetEntityId == 0) return StopRange;
        if (unit.InteractionCorpseId != 0 && unit.TargetEntityId == unit.InteractionCorpseId) return StopRange;
        if (!fr.IsAlive(unit.TargetEntityId)) return StopRange;

        var reach = config.attackRangeRanged + fr.GetEntityRadius(unit.TargetEntityId) - RangedStopMargin;
        return Mathf.Max(StopRange, reach);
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

    /**
     * Можно ли сдвинуть юнита index в desiredPosition: базы, блокирующие спеллы, горы трупов
     * и другие юниты (по позициям начала тика, только те, что впереди по ходу движения).
     */
    private bool CanMoveTo(Frame frame, int index, Vector2 desiredPosition) {
        return CanMoveTo(frame, index, desiredPosition, out _);
    }

    /** blocker — индекс юнита, который мешает (-1, если мешает не юнит или ничего). */
    private bool CanMoveTo(Frame frame, int index, Vector2 desiredPosition, out int blocker) {
        blocker = -1;
        var self = _units[index];
        var start = _start[index];
        var radius = _radius[index];

        if (IsBlockedByEnemyBase(frame, self.Team, start, desiredPosition, radius)) {
            return false;
        }

        if (IsBlockedBySpell(frame, start, desiredPosition, radius)) {
            return false;
        }

        if (IsBlockedByCorpseMountain(frame, start, desiredPosition, radius)) {
            return false;
        }

        // Невидимость и страх позволяют проходить сквозь юнитов
        if (_ghost[index]) return true;

        var movementDirection = desiredPosition - start;
        var hasMovement = movementDirection.sqrMagnitude > 0.00001f;
        var cx = Mathf.FloorToInt(desiredPosition.x / _cellSize);
        var cy = Mathf.FloorToInt(desiredPosition.y / _cellSize);

        for (var dx = -1; dx <= 1; dx++) {
            for (var dy = -1; dy <= 1; dy++) {
                if (!_buckets.TryGetValue(CellKey(cx + dx, cy + dy), out var bucket)) continue;

                for (var k = 0; k < bucket.Count; k++) {
                    var j = bucket[k];
                    if (j == index || _ghost[j]) continue;

                    var otherPosition = _start[j];
                    if (hasMovement && Vector2.Dot(movementDirection, otherPosition - start) <= 0f) {
                        continue;
                    }

                    var minDistance = radius + _radius[j];
                    if ((desiredPosition - otherPosition).sqrMagnitude < minDistance * minDistance) {
                        blocker = j;
                        return false;
                    }
                }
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
    private static int FindBlockingCorpseMountain(Frame frame, UnitState state, Vector2 desired, float unitRadius) {
        foreach (var pair in frame.Corpses) {
            var corpse = pair.Value;
            if (!corpse.IsMountain || corpse.Health <= 0) continue;

            var config = frame.FindConfig<CorpseConfig>(corpse.ConfigId);
            var pileRadius = config != null ? config.RadiusFor(corpse.Tier) : 1f;
            var minDistance = pileRadius + unitRadius;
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