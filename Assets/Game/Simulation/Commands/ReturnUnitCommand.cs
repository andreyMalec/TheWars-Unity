/** Вернуть юнита с поля в руку (только в фазе закупки). */
public sealed class ReturnUnitCommand : ICommand {
    private readonly Team _team;
    private readonly int _unitId;

    public ReturnUnitCommand(Team team, int unitId) {
        _team = team;
        _unitId = unitId;
    }

    public void Execute(Simulation simulation) {
        simulation.ReturnUnitRequests.Enqueue(new ReturnUnitRequest {
            Team = _team,
            UnitId = _unitId,
        });
    }
}
