using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/** Здания базы: постройка, найм пачкой, тиры и специализация, турели, доход и автодокупка погибших. */
public sealed class BuildingTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;
    private Simulation _sim;
    private BaseState _base;

    [SetUp]
    public void SetUp() {
        _db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        Assert.IsNotNull(_db, "Не найдена база конфигов");
        _db.RebuildCache();
        _sim = new Simulation(_db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = _sim.Frame;

        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            var state = new BaseState {
                Id = _sim.Frame.GenerateEntityId(),
                Team = (Team)i,
                ConfigId = config.id,
                Position = _sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth,
                MaxHealth = config.startHealth,
                Epoch = _db.Epoches[0],
                Resources = 5000,
                Slots = new Slot[config.slotPositions.Length],
            };
            for (var j = 0; j < state.Slots.Length; j++) state.Slots[j] = new Slot();
            if (state.Slots.Length > 0) state.Slots[0].IsActive = true;
            _sim.Frame.AddBase(state);
        }

        _sim.Frame.TryFindBaseByTeam(Team.Left, out _base);
    }

    private void Run(ICommand command) {
        _sim.EnqueueCommand(command);
        _sim.Tick();
    }

    private UnitConfig Unit => _db.GetConfig<UnitConfig>(_base.Epoch, EntityType.Type1);
    private BuildingConfig Barracks => _sim.Frame.Layout.FindUnitBuilding(EntityType.Type1);
    private BuildingState BarracksState => BuildingUtility.StateOf(_base, Barracks);

    [Test]
    public void HireRequiresBarracksAndBuysInBatch() {
        Assert.IsNotNull(Unit);
        Assert.IsNotNull(Barracks, "В раскладке нет казармы Type1");

        Run(new BuyUnitCommand(Team.Left, Unit, 3));
        Assert.AreEqual(0, _base.Hand.CountOf(Unit.id), "Без казармы нанимать нельзя");

        var before = _base.Resources;
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Assert.AreEqual(0, BarracksState.Tier);
        Assert.AreEqual(before - Barracks.tiers[0].cost, _base.Resources);

        before = _base.Resources;
        Run(new BuyUnitCommand(Team.Left, Unit, 3));
        Assert.AreEqual(3, _base.Hand.CountOf(Unit.id));
        Assert.AreEqual(before - 3 * Unit.cost, _base.Resources);

        // Покупка ограничена ресурсами
        _base.Resources = Unit.cost * 2 + 1;
        Run(new BuyUnitCommand(Team.Left, Unit, 5));
        Assert.AreEqual(5, _base.Hand.CountOf(Unit.id));
        Assert.AreEqual(1, _base.Resources);
    }

    [Test]
    public void TiersAndSpecializationBoostUnits() {
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Run(new BuyUnitCommand(Team.Left, Unit, 1));
        Run(new SpawnUnitCommand(Team.Left, Unit.id));
        var unit = _sim.Frame.Units.Values.Single(u => u.Team == Team.Left && u.IsAlive);

        for (var tier = 1; tier <= Barracks.MaxTier; tier++) {
            Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
            Assert.AreEqual(tier, BarracksState.Tier);
            AssertBonusApplied(unit);
        }

        // Выше последнего тира — только специализация
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Assert.AreEqual(Barracks.MaxTier, BarracksState.Tier);

        if (!Barracks.HasSpecializations) return;
        Run(new SpecializeBuildingCommand(Team.Left, Barracks.id, 0));
        Assert.AreEqual(0, BarracksState.Specialization);
        Assert.AreEqual(Barracks.SpecializationTier, BarracksState.DisplayTier(Barracks));
        AssertBonusApplied(unit);

        // Специализация выбирается один раз
        Run(new SpecializeBuildingCommand(Team.Left, Barracks.id, 1));
        Assert.AreEqual(0, BarracksState.Specialization);
    }

    private void AssertBonusApplied(UnitState unit) {
        var bonus = BuildingUtility.UnitBonus(_sim.Frame, _base, Unit.entityType);
        Assert.AreEqual(Mathf.RoundToInt(Unit.maxHealth * (1f + bonus.unitHealth)), unit.MaxHealth);
        Assert.AreEqual(unit.MaxHealth, unit.Health);
        Assert.AreEqual(Unit.damage * (1f + bonus.unitDamage), unit.Stats.Get(StatType.Damage), 0.001f);
    }

    [Test]
    public void SlotsAndTurretsRequireTowers() {
        var towers = _sim.Frame.Layout.FindFirst(BuildingKind.Towers);
        Assert.IsNotNull(towers);
        if (_base.Slots.Length < 2) Assert.Ignore("У базы меньше двух слотов");

        Run(new BuySlotCommand(Team.Left));
        Assert.IsFalse(_base.Slots[1].IsActive, "Без мастерской башен слоты не открываются");

        Run(new UpgradeBuildingCommand(Team.Left, towers.id));
        Run(new BuySlotCommand(Team.Left));
        Assert.IsTrue(_base.Slots[1].IsActive);

        var turret = _db.GetConfig<TurretConfig>(_base.Epoch, EntityType.Type1);
        if (turret == null) return;
        Run(new BuildTurretCommand(Team.Left, turret.id, TurretSlot.Slot1));
        Assert.IsTrue(_base.Slots[0].HasTurret);

        Run(new UpgradeBuildingCommand(Team.Left, towers.id));
        var state = _sim.Frame.Turrets[_base.Slots[0].TurretId];
        var bonus = BuildingUtility.TurretBonus(_sim.Frame, _base);
        Assert.AreEqual(1f + bonus.turretDamage, state.DamageMultiplier, 0.001f);
    }

    [Test]
    public void ArchitectGatesBonusBuildings() {
        var bonus = _sim.Frame.Layout.Buildings.FirstOrDefault(b => b.kind == BuildingKind.Bonus);
        var architect = _sim.Frame.Layout.FindFirst(BuildingKind.Architect);
        if (bonus == null || architect == null) Assert.Ignore("В раскладке нет архитектора или бонусных зданий");

        Run(new UpgradeBuildingCommand(Team.Left, bonus.id));
        Assert.IsFalse(BuildingUtility.StateOf(_base, bonus).IsBuilt, "Без архитектора заказывать нельзя");

        for (var i = 0; i <= bonus.requiredArchitectTier; i++) {
            Run(new UpgradeBuildingCommand(Team.Left, architect.id));
        }

        Run(new UpgradeBuildingCommand(Team.Left, bonus.id));
        Assert.IsTrue(BuildingUtility.StateOf(_base, bonus).IsBuilt);
    }

    [Test]
    public void IncomeAndAutoRebuyAfterBattle() {
        var mine = _sim.Frame.Layout.FindFirst(BuildingKind.Economy);
        Assert.IsNotNull(mine);
        Run(new UpgradeBuildingCommand(Team.Left, mine.id));
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Run(new SetAutoRebuyCommand(Team.Left, Barracks.id, true));
        Assert.IsTrue(BarracksState.AutoRebuy);

        Run(new BuyUnitCommand(Team.Left, Unit, 1));
        var cell = _sim.Grid.GetHomeCells(Team.Left).First();
        Run(new SpawnUnitCommand(Team.Left, Unit.id, cell));
        var unit = _sim.Frame.Units.Values.Single(u => u.Team == Team.Left && u.IsAlive);

        Run(new StartBattleCommand(Team.Left));
        Assert.IsTrue(_sim.Frame.IsBattlePhase);

        unit.Health = 0;
        _sim.Tick();
        Assert.AreEqual(1, _base.LostUnits.Count);

        var resources = _base.Resources;
        var income = _db.GetConfig<BaseConfig>(_base.ConfigId).incomePerPhase +
                     BuildingUtility.IncomeBonus(_sim.Frame, _base);
        Assert.Greater(BuildingUtility.IncomeBonus(_sim.Frame, _base), 0);

        // Живых юнитов нет — бой заканчивается, погибший докупается сразу на свою клетку
        _sim.Tick();
        Assert.IsTrue(_sim.Frame.IsBuyPhase);
        var reborn = _sim.Frame.Units.Values.Where(u => u.Team == Team.Left && u.IsAlive).ToList();
        Assert.AreEqual(1, reborn.Count);
        Assert.AreEqual(cell, reborn[0].HomeCell);
        Assert.AreNotEqual(unit.Id, reborn[0].Id);
        Assert.AreEqual(resources + income - Unit.cost, _base.Resources);
        Assert.AreEqual(0, _base.LostUnits.Count);
    }

    [Test]
    public void UnitReturnsFromFieldToHand() {
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Run(new BuyUnitCommand(Team.Left, Unit, 1));
        Run(new SpawnUnitCommand(Team.Left, Unit.id));
        var unit = _sim.Frame.Units.Values.Single(u => u.Team == Team.Left && u.IsAlive);
        Assert.AreEqual(0, _base.Hand.CountOf(Unit.id));

        var resources = _base.Resources;
        Run(new ReturnUnitCommand(Team.Left, unit.Id));
        Assert.IsFalse(_sim.Frame.Units.ContainsKey(unit.Id));
        Assert.AreEqual(1, _base.Hand.CountOf(Unit.id));
        Assert.AreEqual(resources, _base.Resources, "Возврат в руку не меняет ресурсы");
    }

    [Test]
    public void SpecializationResetsOnEpochChange() {
        if (!Barracks.HasSpecializationsFor(_base.Epoch)) Assert.Ignore("У казармы нет специализаций");
        for (var i = 0; i <= Barracks.MaxTier; i++) {
            Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        }

        Run(new SpecializeBuildingCommand(Team.Left, Barracks.id, 0));
        Assert.IsTrue(BarracksState.IsSpecialized);

        var epoch = _base.Epoch;
        _base.ResourcesCollected = 100000;
        Run(new UpgradeBaseCommand(Team.Left));
        if (_base.Epoch == epoch) Assert.Ignore("Нет следующей эпохи с конфигом базы");

        Assert.IsFalse(BarracksState.IsSpecialized, "Специализация сбрасывается при смене эпохи");
        Assert.AreEqual(Barracks.MaxTier, BarracksState.Tier, "Тир здания сохраняется");
    }
}
