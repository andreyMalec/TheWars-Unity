using System.Linq;
using NUnit.Framework;
using UnityEditor;

/** Статистика боя по типам юнитов и групповая перестановка (лассо). */
public sealed class BattleStatsTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;
    private Simulation _sim;
    private UnitConfig _unit;
    private Frame Fr => _sim.Frame;

    [SetUp]
    public void SetUp() {
        _db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        _db.RebuildCache(false);
        _sim = new Simulation(_db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = Fr;
        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            Fr.AddBase(new BaseState {
                Id = Fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = _sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = 1000000, MaxHealth = 1000000, Epoch = _db.Epoches[0], Slots = new Slot[0],
            });
        }

        _unit = _db.GetConfig<UnitConfig>(_db.Epoches[0], EntityType.Type1);
    }

    [TearDown]
    public void TearDown() => _db.RebuildCache();

    private UnitState Add(Team team, int column, int row) {
        var unit = UnitDeployUtility.CreateUnit(Fr, team, _unit, new GridCoord(column, row));
        Fr.AddUnit(unit);
        return unit;
    }

    [Test]
    public void DamageAndKillsAreCountedByUnitType() {
        Add(Team.Left, 2, _sim.Grid.Rows - 1);
        Add(Team.Left, 3, _sim.Grid.Rows - 1);
        Add(Team.Right, 2, 0);
        _sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        _sim.Tick();
        for (var i = 0; i < Simulation.TickRate * 60 && Fr.IsBattlePhase; i++) _sim.Tick();

        var stats = Fr.Stats;
        Assert.AreEqual(1, stats.Rounds.Count(), "Один бой — один раунд статистики");
        long Get(BattleStat stat, Team team) => stats.Sum(stat, 0).TryGetValue((team, _unit.id), out var v) ? v : 0;

        Assert.Greater(Get(BattleStat.DamageDealt, Team.Left), 0);
        // Весь урон Left пришёлся по Right (и наоборот)
        Assert.AreEqual(Get(BattleStat.DamageDealt, Team.Left), Get(BattleStat.DamageTaken, Team.Right));
        Assert.AreEqual(Get(BattleStat.DamageDealt, Team.Right), Get(BattleStat.DamageTaken, Team.Left));
        Assert.AreEqual(1, Get(BattleStat.Deaths, Team.Right), "Двое против одного: правый погиб");
        Assert.AreEqual(1, Get(BattleStat.Kills, Team.Left));
    }

    [Test]
    public void GroupMoveIsAtomic() {
        var row = _sim.Grid.Rows - 1;
        var a = Add(Team.Left, 0, row);
        var b = Add(Team.Left, 1, row);
        var blocker = Add(Team.Left, 3, row);

        // Сдвиг вправо на 1: b занимает клетку a — внутри группы можно
        _sim.EnqueueCommand(new MoveUnitsCommand(Team.Left, new[] { a.Id, b.Id },
            new[] { new GridCoord(1, row), new GridCoord(2, row) }));
        _sim.Tick();
        Assert.AreEqual(new GridCoord(1, row), a.HomeCell);
        Assert.AreEqual(new GridCoord(2, row), b.HomeCell);

        // Ещё вправо: клетку b займёт чужой для группы юнит — не двигается никто
        _sim.EnqueueCommand(new MoveUnitsCommand(Team.Left, new[] { a.Id, b.Id },
            new[] { new GridCoord(2, row), new GridCoord(3, row) }));
        _sim.Tick();
        Assert.AreEqual(new GridCoord(1, row), a.HomeCell, "Группа двигается целиком или не двигается");
        Assert.AreEqual(new GridCoord(2, row), b.HomeCell);
        Assert.AreEqual(new GridCoord(3, row), blocker.HomeCell);
    }
}
