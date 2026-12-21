/** Отладка: начислить (или списать при отрицательном значении) ресурсы базе команды. */
public sealed class DebugAddResourcesCommand : ICommand {
    private readonly Team _team;
    private readonly int _amount;

    public DebugAddResourcesCommand(Team team, int amount) {
        _team = team;
        _amount = amount;
    }

    public void Execute(Simulation simulation) {
        if (!simulation.Frame.TryFindBaseByTeam(_team, out var baseState)) return;
        // Еда и все ресурсы уже открытых эпох
        for (var i = 0; i < ResourceBank.Count; i++) {
            var type = (ResourceType)i;
            if (!ResourceUtility.IsUnlocked(simulation.Frame, baseState, type)) continue;
            baseState.Bank.Add(type, _amount);
        }

        if (_amount > 0) baseState.ResourcesCollected += _amount;
    }
}
