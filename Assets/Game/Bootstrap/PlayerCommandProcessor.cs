public class PlayerCommandProcessor : PlayerInputListener {
    private readonly Simulation _simulation;

    public PlayerCommandProcessor(Simulation simulation) {
        _simulation = simulation;
    }

    public void OnPlayerInput(PlayerInput input) {
        var fr = _simulation.Frame;
        var team = fr.LocalPlayerTeam();
        ICommand command = null;
        switch (input) {
            case PlayerInput.UpgradeBase:
                command = new UpgradeBaseCommand(team); break;
            case PlayerInput.SpecialWeapon:
                command = new SpecialWeaponCommand(team); break;
            case PlayerInput.BuyUnit buy:
                command = OnInputBuyUnit(fr, buy); break;
            case PlayerInput.PlaceUnit place:
                command = new SpawnUnitCommand(team, place.UnitConfigId, place.Cell); break;
            case PlayerInput.MoveUnit move:
                command = new MoveUnitCommand(team, move.UnitId, move.Cell); break;
            case PlayerInput.BuySlot:
                command = new BuySlotCommand(team); break;
            case PlayerInput.BuildTurret build:
                command = OnInputBuildTurret(fr, build); break;
            case PlayerInput.DestroyTurret destroy:
                command = OnInputDestroyTurret(fr, destroy); break;
            case PlayerInput.StartBattle:
                command = OnInputStartBattle(fr); break;
        }

        if (command != null)
            _simulation.EnqueueCommand(command);
    }

    private ICommand OnInputBuyUnit(Frame fr, PlayerInput.BuyUnit input) {
        var team = fr.LocalPlayerTeam();
        if (!fr.TryFindBaseByTeam(team, out var baseState)) return null;
        var unit = fr.FindConfig<UnitConfig>(baseState.Epoch, (EntityType)input.UnitIndex);
        if (unit == null) return null;
        return new BuyUnitCommand(team, unit);
    }

    private ICommand OnInputBuildTurret(Frame fr, PlayerInput.BuildTurret input) {
        var team = fr.LocalPlayerTeam();
        if (!fr.TryFindBaseByTeam(team, out var baseState)) return null;
        var turret = fr.FindConfig<TurretConfig>(baseState.Epoch, (EntityType)input.TurretIndex);
        return new BuildTurretCommand(team, turret.id, (TurretSlot)input.SlotIndex);
    }

    private ICommand OnInputDestroyTurret(Frame fr, PlayerInput.DestroyTurret input) {
        var team = fr.LocalPlayerTeam();
        return new DestroyTurretCommand(team, (TurretSlot)input.SlotIndex);
    }

    private ICommand OnInputStartBattle(Frame fr) {
        var team = fr.LocalPlayerTeam();
        return new StartBattleCommand(team);
    }
}