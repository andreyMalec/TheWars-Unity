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
            s.MoveGroupRequests.Clear();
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

        while (s.MoveGroupRequests.Count > 0) {
            MoveGroup(fr, s.MoveGroupRequests.Dequeue());
        }

        while (s.ReturnUnitRequests.Count > 0) {
            ReturnUnit(fr, s.ReturnUnitRequests.Dequeue());
        }
    }

    /** Группа переставляется атомарно: все клетки на своей половине, разные и не заняты юнитами вне группы. */
    private static void MoveGroup(Frame fr, MoveGroupRequest request) {
        if (request.UnitIds == null || request.Cells == null || request.UnitIds.Length != request.Cells.Length) return;
        var count = request.UnitIds.Length;
        var units = new UnitState[count];
        for (var i = 0; i < count; i++) {
            if (!fr.TryFindUnit(request.UnitIds[i], out var unit) || !unit.IsAlive || unit.Team != request.Team) return;
            if (!fr.Grid.IsInTeamHalf(request.Team, request.Cells[i])) return;
            for (var j = 0; j < i; j++) {
                if (request.Cells[j] == request.Cells[i] || units[j] == unit) return;
            }

            units[i] = unit;
        }

        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (!other.IsAlive || System.Array.IndexOf(units, other) >= 0) continue;
            if (System.Array.IndexOf(request.Cells, other.HomeCell) >= 0) return;
        }

        for (var i = 0; i < count; i++) {
            units[i].HomeCell = request.Cells[i];
            units[i].Position = fr.Grid.CellCenter(request.Cells[i]);
            units[i].LastTargetPosition = units[i].Position;
        }
    }

    private static void BuyUnit(Frame fr, BuyUnitRequest request) {
        if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) return;

        var unitConfig = fr.FindConfig<UnitConfig>(request.UnitConfigId);
        if (unitConfig == null) return;
        // Юнитов нанимает казарма их типа
        if (!BuildingUtility.CanHire(fr, baseState, unitConfig)) return;

        var count = request.Count > 0 ? request.Count : 1;
        var price = ResourceUtility.PriceOf(unitConfig);
        var bought = 0;
        while (bought < count && baseState.Bank.TryPay(price)) {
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
        // Раненого в руку не вернуть: иначе он вышел бы на поле снова здоровым (лечение — в лазарете)
        if (unit.Health < unit.MaxHealth) return;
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
