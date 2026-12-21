/// <summary>
/// ИИ в фазе закупки: строит казарму нужного типа (с автодокупкой погибших),
/// покупает юнитов в руку и выставляет их на свободные клетки своей половины.
/// </summary>
public sealed class AISystem : ISystem {
    private const EntityType PreferredUnit = EntityType.Type2;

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

        var unit = fr.FindConfig<UnitConfig>(baseState.Epoch, PreferredUnit);
        if (unit == null) return;

        // Без казармы нанимать нельзя — сначала строим её
        var barracks = fr.Layout.FindUnitBuilding(PreferredUnit);
        if (barracks != null && !BuildingUtility.IsActive(fr, baseState, barracks)) {
            if (barracks.tiers.Length > 0 && baseState.Bank.CanAfford(ResourceUtility.PriceOf(barracks.tiers[0]))) {
                s.EnqueueCommand(new UpgradeBuildingCommand(Team.Right, barracks.id));
                s.EnqueueCommand(new SetAutoRebuyCommand(Team.Right, barracks.id, true));
            }

            return;
        }

        // Покупаем, только если есть куда поставить
        if (!UnitDeployUtility.TryFindFreeCell(fr, Team.Right, out _)) return;

        if (baseState.Bank.CanAfford(ResourceUtility.PriceOf(unit))) {
            s.EnqueueCommand(new BuyUnitCommand(Team.Right, unit));
        }
    }
}
