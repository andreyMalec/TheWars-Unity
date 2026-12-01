public sealed class AISystem : ISystem {
    public void Init(Simulation simulation) {
    }

    public void Run(Simulation s, Frame fr) {
        // if (fr.TryFindBaseByTeam(Team.Left, out var baseState1)) {
        //     if (baseState1.Resources >= _melee.cost) {
        //         s.EnqueueCommand(new SpawnUnitCommand(Team.Left, _melee));
        //     }
        // }

        if (fr.TryFindBaseByTeam(Team.Right, out var baseState2)) {
            var melee = fr.FindConfig<UnitConfig>(baseState2.Epoch, EntityType.Type1);
            if (baseState2.Resources >= melee.cost) {
                s.EnqueueCommand(new SpawnUnitCommand(Team.Right, melee));
            }
        }
    }
}