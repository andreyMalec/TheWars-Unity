using UnityEngine;

/// <summary>
/// Покупка и расстановка юнитов (только в фазе закупки):
///   - покупка: списываются ресурсы, карточка юнита кладётся в руку;
///   - выставление: карточка из руки превращается в юнита на свободной клетке своей половины;
///   - перестановка: юнит переносится на другую свободную клетку своей половины.
/// </summary>
public sealed class SpawnSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBuyPhase) {
            // В фазе боя покупать и расставлять нельзя — заявки отбрасываются
            s.BuyUnitRequests.Clear();
            s.SpawnRequests.Clear();
            s.MoveUnitRequests.Clear();
            s.ReturnUnitRequests.Clear();
            return;
        }

        while (s.BuyUnitRequests.Count > 0) {
            BuyUnit(fr, s.BuyUnitRequests.Dequeue());
        }

        while (s.SpawnRequests.Count > 0) {
            SpawnUnit(fr, s.SpawnRequests.Dequeue());
        }

        while (s.MoveUnitRequests.Count > 0) {
            MoveUnit(fr, s.MoveUnitRequests.Dequeue());
        }

        while (s.ReturnUnitRequests.Count > 0) {
            ReturnUnit(fr, s.ReturnUnitRequests.Dequeue());
        }
    }

    private static void BuyUnit(Frame fr, BuyUnitRequest request) {
        if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) return;

        var unitConfig = fr.FindConfig<UnitConfig>(request.UnitConfigId);
        if (unitConfig == null) return;
        // Юнитов нанимает казарма их типа
        if (!BuildingUtility.CanHire(fr, baseState, unitConfig)) return;

        var count = request.Count > 0 ? request.Count : 1;
        var bought = 0;
        while (bought < count && baseState.Resources >= unitConfig.cost) {
            baseState.Resources -= unitConfig.cost;
            bought++;
        }

        if (bought == 0) return;
        baseState.Hand.Add(unitConfig.id, bought);
        Debug.Log(
            $"[SpawnSystem] Bought {bought} unit(s) (Team {request.Team}, Config {unitConfig.id}) to hand. Remaining resources: {baseState.Resources}");
    }

    private static void SpawnUnit(Frame fr, SpawnUnitRequest request) {
        if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) return;
        if (baseState.Hand.CountOf(request.UnitConfigId) <= 0) return;

        var unitConfig = fr.FindConfig<UnitConfig>(request.UnitConfigId);
        if (unitConfig == null) return;

        GridCoord cell;
        if (request.HasSpawnCell) {
            if (!UnitDeployUtility.CanDeploy(fr, request.Team, request.SpawnCell)) return;
            cell = request.SpawnCell;
        } else if (!UnitDeployUtility.TryFindFreeCell(fr, request.Team, out cell)) {
            return;
        }

        if (!baseState.Hand.TryTake(request.UnitConfigId)) return;

        var state = UnitDeployUtility.CreateUnit(fr, request.Team, unitConfig, cell);
        fr.AddUnit(state);
        Debug.Log(
            $"[SpawnSystem] Placed unit (Team {request.Team}, Config {state.ConfigId}) at cell {cell}.");
    }

    /** Юнит уходит с поля обратно в руку карточкой (без возврата ресурсов). */
    private static void ReturnUnit(Frame fr, ReturnUnitRequest request) {
        if (!fr.TryFindUnit(request.UnitId, out var unit)) return;
        if (!unit.IsAlive || unit.Team != request.Team || unit.Temporary) return;
        if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) return;

        fr.RemoveUnit(unit.Id);
        baseState.Hand.Add(unit.ConfigId);
        Debug.Log($"[SpawnSystem] Returned unit (Team {request.Team}, Config {unit.ConfigId}) to hand.");
    }

    private static void MoveUnit(Frame fr, MoveUnitRequest request) {
        if (!fr.TryFindUnit(request.UnitId, out var unit)) return;
        if (!unit.IsAlive || unit.Team != request.Team) return;
        if (unit.HomeCell == request.Cell) return;
        if (!UnitDeployUtility.CanDeploy(fr, request.Team, request.Cell, unit.Id)) return;

        unit.HomeCell = request.Cell;
        unit.Position = fr.Grid.CellCenter(request.Cell);
        unit.LastTargetPosition = unit.Position;
    }
}
