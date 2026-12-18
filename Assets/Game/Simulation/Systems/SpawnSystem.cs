using System.Collections.Generic;
using UnityEngine;

public sealed class SpawnSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        SpawnTeam(s, fr, s.SpawnQueue, Team.Left);
        SpawnTeam(s, fr, s.SpawnQueue, Team.Right);
    }

    private void SpawnTeam(Simulation s, Frame fr, SpawnQueue queue, Team team) {
        if (!fr.TryFindBaseByTeam(team, out var baseState)) return;

        while (queue.Count(team) > 0 ) {
            var spawnUnitRequest = queue.Dequeue(team);

            var unitConfig = fr.FindConfig<UnitConfig>(spawnUnitRequest.UnitConfigId);
            if (baseState.Resources < unitConfig.cost) {
                break;
            }

            baseState.Resources -= unitConfig.cost;
            baseState.SpawnQueue.Enqueue(spawnUnitRequest);
        }

        if (baseState.SpawnQueue.Count > 0 && baseState.SpawnProgress == null) {
            var r = baseState.SpawnQueue.Dequeue();
            var unitConfig = fr.FindConfig<UnitConfig>(r.UnitConfigId);

            baseState.SpawnProgress = new SpawnProgress() {
                Request = r,
                Timer = unitConfig.spawnTicks,
                SpawnTicks = unitConfig.spawnTicks
            };
        }
        if (baseState.SpawnProgress == null) return;
        var request = baseState.SpawnProgress.Request;
        if (baseState.SpawnProgress.Timer > 0) {
            baseState.SpawnProgress.Timer--;
            return;
        }

        var config = fr.FindConfig<UnitConfig>(request.UnitConfigId);
        var grid = fr.Grid;
        if (!TrySelectSpawnCell(fr, grid, request, config, out var cell)) {
            // Все клетки домашнего ряда заняты — ждём следующий тик
            return;
        }

        var state = new UnitState {
            Id = fr.GenerateEntityId(),
            Team = request.Team,
            ConfigId = request.UnitConfigId,
            Position = grid.CellCenter(cell),
            Direction = team == Team.Left ? UnitDirection.Right : UnitDirection.Left,
            Health = config.maxHealth,
            MaxHealth = config.maxHealth,
            TargetEntityId = 0,
            IsAlive = true,
            Attack = new AttackState() {
                RecoveryTick = fr.Tick + 1,
            }
        };
        state.Stats.SetBase(StatType.MoveSpeed, config.speed);
        state.Abilities.Init(config, fr.Tick);
        state.Tags.Set(config.tags);

        fr.AddUnit(state);
        Debug.Log(
            $"[SpawnSystem] Spawned unit (Team {team}, Config {state.ConfigId}) at cell ({cell.Column},{cell.Row}). Remaining resources: {baseState.Resources}");
        baseState.SpawnProgress = null;
    }

    private static bool TrySelectSpawnCell(
        Frame frame, IsometricGrid grid, SpawnUnitRequest request, UnitConfig config, out GridCoord cell
    ) {
        // Ручной выбор клетки на своей половине (на будущее)
        if (request.HasSpawnCell &&
            grid.IsInTeamHalf(request.Team, request.SpawnCell) &&
            IsCellFree(frame, request.Team, config, grid, request.SpawnCell)) {
            cell = request.SpawnCell;
            return true;
        }

        // Пока — случайная свободная клетка в ряду у своей базы
        var freeCells = new List<GridCoord>();
        foreach (var homeCell in grid.GetHomeCells(request.Team)) {
            if (IsCellFree(frame, request.Team, config, grid, homeCell)) {
                freeCells.Add(homeCell);
            }
        }

        if (freeCells.Count == 0) {
            cell = default;
            return false;
        }

        cell = freeCells[Random.Range(0, freeCells.Count)];
        return true;
    }

    private static bool IsCellFree(
        Frame frame, Team team, UnitConfig config, IsometricGrid grid, GridCoord cell
    ) {
        var cellCenter = grid.CellCenter(cell);
        var radius = config.movementCenter.x;

        foreach (var pair in frame.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var otherConfig = frame.FindConfig<UnitConfig>(unit.ConfigId);
            var otherRadius = otherConfig != null ? otherConfig.movementCenter.x : radius;
            var minDistance = radius + otherRadius;
            if (unit.Position.FlatSqrDistanceTo(cellCenter) < minDistance * minDistance) {
                return false;
            }
        }

        return true;
    }
}
