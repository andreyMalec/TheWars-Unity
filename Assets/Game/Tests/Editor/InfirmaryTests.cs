using System.Linq;
using NUnit.Framework;
using UnityEditor;

/** Выжившие после боя не лечатся сами; лазарет лечит за еду; раненого нельзя вернуть в руку. */
public sealed class InfirmaryTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;
    private Simulation _sim;
    private BaseState _base;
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
                Health = 100000, MaxHealth = 100000, Epoch = _db.Epoches[0], Resources = 1000,
                Slots = new Slot[0],
            });
        }

        Fr.TryFindBaseByTeam(Team.Left, out _base);
    }

    [TearDown]
    public void TearDown() => _db.RebuildCache();

    private void Run(ICommand command) {
        _sim.EnqueueCommand(command);
        _sim.Tick();
    }

    /** Юнит Left, раненный в бою: бой заканчивается, когда врагов нет. */
    private UnitState WoundedSurvivor() {
        var unit = UnitDeployUtility.CreateUnit(Fr, Team.Left,
            _db.GetConfig<UnitConfig>(_db.Epoches[0], EntityType.Type1), new GridCoord(2, _sim.Grid.Rows - 1));
        Fr.AddUnit(unit);
        Run(new StartBattleCommand(Team.Left));
        unit.Health = unit.MaxHealth / 3;
        for (var i = 0; i < Simulation.TickRate * 60 && Fr.IsBattlePhase; i++) _sim.Tick();
        Assert.IsTrue(Fr.IsBuyPhase, "Бой не закончился");
        Assert.IsTrue(unit.IsAlive);
        return unit;
    }

    [Test]
    public void SurvivorsKeepWoundsAfterBattle() {
        var unit = WoundedSurvivor();
        Assert.Less(unit.Health, unit.MaxHealth, "Выживший не должен вылечиться сам");
    }

    [Test]
    public void InfirmaryHealsForFood() {
        var unit = WoundedSurvivor();
        var infirmary = InfirmaryUtility.Infirmary(Fr);
        Assert.IsNotNull(infirmary, "В раскладке нет лазарета");

        // Без лазарета лечение не работает
        var food = _base.Resources;
        Run(new HealUnitsCommand(Team.Left));
        Assert.Less(unit.Health, unit.MaxHealth);
        Assert.AreEqual(food, _base.Resources);

        Run(new UpgradeBuildingCommand(Team.Left, infirmary.id));
        Assert.IsTrue(InfirmaryUtility.IsAvailable(Fr, _base));
        var price = InfirmaryUtility.Price(Fr, _base);
        Assert.Greater(price, 0);
        food = _base.Resources;
        Run(new HealUnitsCommand(Team.Left));
        Assert.AreEqual(unit.MaxHealth, unit.Health, "Лечение до полного");
        Assert.AreEqual(food - price, _base.Resources, "Лечение стоит еды");
        Assert.AreEqual(0, InfirmaryUtility.Price(Fr, _base));
    }

    [Test]
    public void PartialHealWhenNotEnoughFood() {
        var unit = WoundedSurvivor();
        Run(new UpgradeBuildingCommand(Team.Left, InfirmaryUtility.Infirmary(Fr).id));
        var before = unit.Health;
        var price = InfirmaryUtility.Price(Fr, _base);
        _base.Resources = price / 2;
        Assert.Greater(_base.Resources, 0);
        Run(new HealUnitsCommand(Team.Left));
        Assert.AreEqual(0, _base.Resources, "Потрачена вся еда");
        Assert.Greater(unit.Health, before);
        Assert.Less(unit.Health, unit.MaxHealth);
    }

    [Test]
    public void WoundedUnitCannotReturnToHand() {
        var unit = WoundedSurvivor();
        Run(new ReturnUnitCommand(Team.Left, unit.Id));
        Assert.IsTrue(Fr.Units.ContainsKey(unit.Id), "Раненый остаётся на поле");
        Assert.IsTrue(_base.Hand.IsEmpty);
    }

    [Test]
    public void BuildingUpgradeDoesNotHealWounded() {
        var unit = WoundedSurvivor();
        var health = unit.Health;
        Run(new UpgradeBuildingCommand(Team.Left, Fr.Layout.FindUnitBuilding(EntityType.Type1).id));
        Assert.AreEqual(health, unit.Health, "Пересчёт бонусов не лечит");
    }
}
