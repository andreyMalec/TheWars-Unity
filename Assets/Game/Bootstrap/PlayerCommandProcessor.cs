public class PlayerCommandProcessor : PlayerInputListener {
    private readonly Simulation _simulation;

    public PlayerCommandProcessor(Simulation simulation) {
        _simulation = simulation;
    }

    public void OnPlayerInput(PlayerInput input) {
        var fr = _simulation.Frame;
        var team = fr.LocalPlayerTeam();
        ICommand command = input switch {
            PlayerInput.UpgradeBase => new UpgradeBaseCommand(team),
            PlayerInput.SpecialWeapon => new SpecialWeaponCommand(team),
            PlayerInput.HireUnits hire => new BuyUnitCommand(team, hire.UnitConfigId, hire.Count),
            PlayerInput.PlaceUnit place => new SpawnUnitCommand(team, place.UnitConfigId, place.Cell),
            PlayerInput.MoveUnit move => new MoveUnitCommand(team, move.UnitId, move.Cell),
            PlayerInput.MoveUnits group => new MoveUnitsCommand(team, group.UnitIds, group.Cells),
            PlayerInput.ReturnUnit back => new ReturnUnitCommand(team, back.UnitId),
            PlayerInput.BuySlot => new BuySlotCommand(team),
            PlayerInput.HealUnits => new HealUnitsCommand(team),
            PlayerInput.BuildTurret build => new BuildTurretCommand(team, build.TurretConfigId,
                (TurretSlot)build.SlotIndex),
            PlayerInput.DestroyTurret destroy => new DestroyTurretCommand(team, (TurretSlot)destroy.SlotIndex),
            PlayerInput.UpgradeBuilding upgrade => new UpgradeBuildingCommand(team, upgrade.BuildingId),
            PlayerInput.SpecializeBuilding spec => new SpecializeBuildingCommand(team, spec.BuildingId, spec.Index),
            PlayerInput.SetAutoRebuy rebuy => new SetAutoRebuyCommand(team, rebuy.BuildingId, rebuy.Enabled),
            PlayerInput.StartBattle => new StartBattleCommand(team),
            _ => null,
        };

        if (command != null)
            _simulation.EnqueueCommand(command);
    }
}
