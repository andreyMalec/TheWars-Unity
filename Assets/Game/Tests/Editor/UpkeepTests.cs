using NUnit.Framework;
using UnityEditor;

/** Содержание армии: после боя за юнитов на поле платится еда; не хватает — дешёвые юниты уходят. */
public sealed class UpkeepTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;
    private Simulation _sim;
    private BaseState _base;
    private UnitConfig _unit;
    private Frame Fr => _sim.Frame;

    [SetUp]
    public void SetUp() {
        _db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        _db.RebuildCache();
        _sim = new Simulation(_db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = Fr;
        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            Fr.AddBase(new BaseState {
                Id = Fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = _sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = 100000, MaxHealth = 100000, Epoch = _db.Epoches[0], Slots = new Slot[0],
            });
        }

        Fr.TryFindBaseByTeam(Team.Left, out _base);
        _unit = _db.GetConfig<UnitConfig>(_db.Epoches[0], EntityType.Type1);
    }

    [TearDown]
    public void TearDown() => _db.RebuildCache();

    private void AddUnits(int count) {
        for (var i = 0; i < count; i++) {
            Fr.AddUnit(UnitDeployUtility.CreateUnit(Fr, Team.Left, _unit, new GridCoord(i, _sim.Grid.Rows - 1)));
        }
    }

    /** Бой без врагов: заканчивается сразу, затем доход и содержание. */
    private void PlayBattle() {
        _sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        _sim.Tick();
        for (var i = 0; i < Simulation.TickRate * 60 && Fr.IsBattlePhase; i++) _sim.Tick();
        Assert.IsTrue(Fr.IsBuyPhase);
    }

    private int Income() {
        var config = Fr.FindConfig<BaseConfig>(_base.ConfigId);
        return config.incomePerPhase + BuildingUtility.IncomeBonus(Fr, _base, ResourceType.Food);
    }

    [Test]
    public void UpkeepIsChargedAfterBattle() {
        AddUnits(3);
        var upkeep = UpkeepUtility.Total(Fr, _sim.World, Team.Left);
        Assert.AreEqual(3 * UpkeepUtility.Of(_sim.World, _unit), upkeep);
        _base.Resources = 1000;
        var expected = 1000 + Income() - upkeep;
        PlayBattle();
        Assert.AreEqual(expected, _base.Resources);
        Assert.AreEqual(3, CountLeft());
    }

    [Test]
    public void UnpaidUnitsDesert() {
        AddUnits(6);
        var upkeep = UpkeepUtility.Of(_sim.World, _unit);
        // Еды хватает ровно на двоих: остальные четверо уходят
        _base.Resources = upkeep * 2;
        var deserted = UpkeepUtility.Charge(_sim, Fr, _base);
        Assert.AreEqual(4, deserted);
        Assert.AreEqual(0, _base.Resources);
        Assert.AreEqual(2, CountLeft());
    }

    private int CountLeft() {
        var count = 0;
        foreach (var pair in Fr.Units) {
            if (pair.Value.IsAlive && pair.Value.Team == Team.Left) count++;
        }

        return count;
    }
}
