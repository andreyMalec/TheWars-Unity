/** Перестановка своего юнита на другую свободную клетку поля (только в фазе закупки). */
public sealed class MoveUnitCommand : ICommand {
    private readonly Team _team;
    private readonly int _unitId;
    private readonly GridCoord _cell;

    public MoveUnitCommand(Team team, int unitId, GridCoord cell) {
        _team = team;
        _unitId = unitId;
        _cell = cell;
    }

    public void Execute(Simulation simulation) {
        simulation.MoveUnitRequests.Enqueue(new MoveUnitRequest {
            Team = _team,
            UnitId = _unitId,
            Cell = _cell,
        });
    }
}
