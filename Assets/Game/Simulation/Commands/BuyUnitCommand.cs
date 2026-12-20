/** Покупка юнита: ресурсы списываются, карточка юнита попадает в руку. */
public sealed class BuyUnitCommand : ICommand {
    private readonly Team _team;
    private readonly ConfigId _unitConfigId;

    public BuyUnitCommand(Team team, ConfigId unitConfigId) {
        _team = team;
        _unitConfigId = unitConfigId;
    }

    public BuyUnitCommand(Team team, UnitConfig unitConfig) : this(team, unitConfig.id) {
    }

    public void Execute(Simulation simulation) {
        simulation.BuyUnitRequests.Enqueue(new BuyUnitRequest {
            Team = _team,
            UnitConfigId = _unitConfigId,
        });
    }
}
