/** Постройка здания (T0) или улучшение до следующего тира; для бонусных зданий — заказ у архитектора. */
public sealed class UpgradeBuildingCommand : ICommand {
    private readonly Team _team;
    private readonly ConfigId _buildingId;

    public UpgradeBuildingCommand(Team team, ConfigId buildingId) {
        _team = team;
        _buildingId = buildingId;
    }

    public void Execute(Simulation simulation) {
        simulation.BuildingRequests.Enqueue(new BuildingRequest {
            Team = _team,
            BuildingConfigId = _buildingId,
            Action = BuildingAction.Upgrade,
        });
    }
}

/** Выбор специализации здания (последний тир). */
public sealed class SpecializeBuildingCommand : ICommand {
    private readonly Team _team;
    private readonly ConfigId _buildingId;
    private readonly int _index;

    public SpecializeBuildingCommand(Team team, ConfigId buildingId, int index) {
        _team = team;
        _buildingId = buildingId;
        _index = index;
    }

    public void Execute(Simulation simulation) {
        simulation.BuildingRequests.Enqueue(new BuildingRequest {
            Team = _team,
            BuildingConfigId = _buildingId,
            Action = BuildingAction.Specialize,
            Value = _index,
        });
    }
}

/** Включить/выключить автоматическую докупку погибших юнитов казармы. */
public sealed class SetAutoRebuyCommand : ICommand {
    private readonly Team _team;
    private readonly ConfigId _buildingId;
    private readonly bool _enabled;

    public SetAutoRebuyCommand(Team team, ConfigId buildingId, bool enabled) {
        _team = team;
        _buildingId = buildingId;
        _enabled = enabled;
    }

    public void Execute(Simulation simulation) {
        simulation.BuildingRequests.Enqueue(new BuildingRequest {
            Team = _team,
            BuildingConfigId = _buildingId,
            Action = BuildingAction.AutoRebuy,
            Value = _enabled ? 1 : 0,
        });
    }
}

/** Лазарет: вылечить всех раненых юнитов команды за еду. */
public sealed class HealUnitsCommand : ICommand {
    private readonly Team _team;

    public HealUnitsCommand(Team team) {
        _team = team;
    }

    public void Execute(Simulation simulation) {
        var infirmary = InfirmaryUtility.Infirmary(simulation.Frame);
        if (infirmary == null) return;
        simulation.BuildingRequests.Enqueue(new BuildingRequest {
            Team = _team,
            BuildingConfigId = infirmary.id,
            Action = BuildingAction.Heal,
        });
    }
}
