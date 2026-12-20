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
    }

    private static void BuyUnit(Frame fr, BuyUnitRequest request) {
        if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) return;

        var unitConfig = fr.FindConfig<UnitConfig>(request.UnitConfigId);
        if (unitConfig == null) return;
        if (baseState.Resources < unitConfig.cost) return;

        baseState.Resources -= unitConfig.cost;
        baseState.Hand.Add(unitConfig.id);
        Debug.Log(
            $"[SpawnSystem] Bought unit (Team {request.Team}, Config {unitConfig.id}) to hand. Remaining resources: {baseState.Resources}");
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
