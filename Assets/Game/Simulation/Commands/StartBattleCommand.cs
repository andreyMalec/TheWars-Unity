public sealed class StartBattleCommand : ICommand {
    private readonly Team _team;

    public StartBattleCommand(Team team) {
        _team = team;
    }

    public void Execute(Simulation simulation) {
        simulation.StartBattleRequests.Enqueue(new StartBattleRequest {
            Team = _team
        });
    }
}