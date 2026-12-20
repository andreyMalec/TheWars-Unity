/// <summary>
/// ИИ: в фазе закупки покупает юнитов в руку и выставляет их на свободные клетки своей половины.
/// </summary>
public sealed class AISystem : ISystem {
    public void Init(Simulation simulation) {
    }

    public void Run(Simulation s, Frame fr) {
        if (!s.AiAutoPlay) return;
        if (!fr.IsBuyPhase) return;
        if (!fr.TryFindBaseByTeam(Team.Right, out var baseState)) return;

        // Сначала выставляем всё, что уже есть в руке
        if (!baseState.Hand.IsEmpty) {
            var entries = baseState.Hand.Entries;
            for (var i = 0; i < entries.Count; i++) {
                for (var n = 0; n < entries[i].Count; n++) {
                    s.EnqueueCommand(new SpawnUnitCommand(Team.Right, entries[i].UnitConfigId));
                }
            }

            return;
        }

        // Покупаем, только если есть куда поставить
        if (!UnitDeployUtility.TryFindFreeCell(fr, Team.Right, out _)) return;

        var melee = fr.FindConfig<UnitConfig>(baseState.Epoch, EntityType.Type2);
        if (melee != null && baseState.Resources >= melee.cost) {
            s.EnqueueCommand(new BuyUnitCommand(Team.Right, melee));
        }
    }
}
