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
        baseState.Resources = UnityEngine.Mathf.Max(0, baseState.Resources + _amount);
        if (_amount > 0) baseState.ResourcesCollected += _amount;
    }
}
