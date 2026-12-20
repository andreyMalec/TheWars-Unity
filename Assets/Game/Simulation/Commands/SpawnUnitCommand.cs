/**
 * Выставление юнита из руки на поле боя.
 * С указанной клеткой — ставит туда (если клетка своя и свободна),
 * без клетки — в случайную свободную клетку своей половины (используется ИИ).
 */
public sealed class SpawnUnitCommand : ICommand {
    private readonly Team _team;
    private readonly ConfigId _unitConfigId;
    private readonly bool _hasCell;
    private readonly GridCoord _cell;

    public SpawnUnitCommand(Team team, ConfigId unitConfigId, GridCoord cell) {
        _team = team;
        _unitConfigId = unitConfigId;
        _hasCell = true;
        _cell = cell;
    }

    public SpawnUnitCommand(Team team, ConfigId unitConfigId) {
        _team = team;
        _unitConfigId = unitConfigId;
        _hasCell = false;
        _cell = default;
    }

    public void Execute(Simulation simulation) {
        simulation.SpawnRequests.Enqueue(new SpawnUnitRequest {
            Team = _team,
            UnitConfigId = _unitConfigId,
            HasSpawnCell = _hasCell,
            SpawnCell = _cell,
        });
    }
}
