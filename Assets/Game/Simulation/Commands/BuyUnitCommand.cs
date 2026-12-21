/** Покупка юнитов: ресурсы списываются, карточки юнитов попадают в руку. */
public sealed class BuyUnitCommand : ICommand {
    private readonly Team _team;
    private readonly ConfigId _unitConfigId;
    private readonly int _count;

    public BuyUnitCommand(Team team, ConfigId unitConfigId, int count = 1) {
        _team = team;
        _unitConfigId = unitConfigId;
        _count = count;
    }

    public BuyUnitCommand(Team team, UnitConfig unitConfig, int count = 1) : this(team, unitConfig.id, count) {
    }

    public void Execute(Simulation simulation) {
        simulation.BuyUnitRequests.Enqueue(new BuyUnitRequest {
            Team = _team,
            UnitConfigId = _unitConfigId,
            Count = _count,
        });
    }
}
