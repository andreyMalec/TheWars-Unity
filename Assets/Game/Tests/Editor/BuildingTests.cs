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
            for (var r = 1; r < ResourceBank.Count; r++) state.Bank[(ResourceType)r] = 5000;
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

        // В первой эпохе доступны T0..T2, дальнейшие тиры требуют следующих эпох
        var reachable = ReachableTier(Barracks);
        for (var tier = 1; tier <= reachable; tier++) {
            Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
            Assert.AreEqual(tier, BarracksState.Tier);
            AssertBonusApplied(unit);
        }

        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Assert.AreEqual(reachable, BarracksState.Tier, "Тир следующей эпохи недоступен");

        if (!Barracks.HasSpecializationsFor(_base.Epoch) || reachable < Barracks.specializationMinTier) return;
        Run(new SpecializeBuildingCommand(Team.Left, Barracks.id, 0));
        Assert.AreEqual(0, BarracksState.Specialization);
        AssertBonusApplied(unit);

        // Специализация выбирается один раз
        Run(new SpecializeBuildingCommand(Team.Left, Barracks.id, 1));
        Assert.AreEqual(0, BarracksState.Specialization);
    }

    /** Новый юнит открывается не сменой эпохи, а тиром казармы, требующим эту эпоху. */
    [Test]
    public void NewEpochUnitUnlockedByBarracksTier() {
        var oldUnit = Unit;
        var newUnit = _db.GetConfig<UnitConfig>(_db.Epoches[1], EntityType.Type1);
        Assert.IsNotNull(newUnit, "Нет юнита Type1 во второй эпохе");

        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        while (BarracksState.Tier < ReachableTier(Barracks)) Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));

        _base.Epoch = _db.Epoches[1];
        Assert.AreEqual(oldUnit, BuildingUtility.HiredUnit(_sim.Frame, _base, Barracks), "Смена эпохи не меняет юнита");
        Assert.IsFalse(BuildingUtility.CanHire(_sim.Frame, _base, newUnit));
        Run(new BuyUnitCommand(Team.Left, newUnit, 1));
        Assert.AreEqual(0, _base.Hand.CountOf(newUnit.id), "Новый юнит ещё закрыт");

        var unlockTier = BarracksState.Tier + 1;
        Assert.AreEqual(newUnit, BuildingUtility.UnitUnlockedByTier(_sim.Frame, _base, Barracks, unlockTier));
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Assert.AreEqual(unlockTier, BarracksState.Tier);
        Assert.AreEqual(newUnit, BuildingUtility.HiredUnit(_sim.Frame, _base, Barracks));
        Assert.IsFalse(BuildingUtility.CanHire(_sim.Frame, _base, oldUnit), "Старый юнит больше не нанимается");
        Run(new BuyUnitCommand(Team.Left, newUnit, 1));
        Assert.AreEqual(1, _base.Hand.CountOf(newUnit.id));
    }

    private int ReachableTier(BuildingConfig config) {
        var tier = -1;
        while (tier + 1 < config.tiers.Length &&
               BuildingUtility.IsEpochReached(_sim.Frame, _base, config.tiers[tier + 1].requiredEpoch)) {
            tier++;
        }

        return tier;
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
                     BuildingUtility.IncomeBonus(_sim.Frame, _base, mine.resource);
        Assert.Greater(BuildingUtility.IncomeBonus(_sim.Frame, _base, mine.resource), 0);
        Assert.AreEqual(ResourceType.Food, mine.resource, "Первое добывающее здание — еда");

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
        // Мастерская башен видна во всех эпохах (казарма может скрыться без юнита своего типа)
        var towers = _sim.Frame.Layout.FindFirst(BuildingKind.Towers);
        if (towers == null || !towers.HasSpecializationsFor(_base.Epoch)) Assert.Ignore("Нет специализаций у башен");
        BuildingState State() => BuildingUtility.StateOf(_base, towers);

        var reachable = ReachableTier(towers);
        for (var i = 0; i <= reachable; i++) {
            Run(new UpgradeBuildingCommand(Team.Left, towers.id));
        }

        Run(new SpecializeBuildingCommand(Team.Left, towers.id, 0));
        Assert.IsTrue(State().IsSpecialized);

        var epoch = _base.Epoch;
        _base.ResourcesCollected = 100000;
        Run(new UpgradeBaseCommand(Team.Left));
        if (_base.Epoch == epoch) Assert.Ignore("Нет следующей эпохи с конфигом базы");

        Assert.IsFalse(State().IsSpecialized, "Специализация сбрасывается при смене эпохи");
        Assert.AreEqual(reachable, State().Tier, "Тир здания сохраняется");

        // Новая эпоха открывает ещё два улучшения
        Assert.AreEqual(Mathf.Min(reachable + 2, towers.MaxTier), ReachableTier(towers));
        Run(new UpgradeBuildingCommand(Team.Left, towers.id));
        Run(new UpgradeBuildingCommand(Team.Left, towers.id));
        Assert.AreEqual(Mathf.Min(reachable + 2, towers.MaxTier), State().Tier);

        // И снова можно выбрать специализацию
        Run(new SpecializeBuildingCommand(Team.Left, towers.id, 1));
        Assert.AreEqual(1, State().Specialization);
    }

    [Test]
    public void EveryResourceHasSourceAndPricesUseEpochResources() {
        var layout = _sim.Frame.Layout;
        for (var i = 0; i < ResourceBank.Count; i++) {
            var type = (ResourceType)i;
            var sources = layout.Buildings.Count(b => b.kind == BuildingKind.Economy && b.resource == type);
            Assert.Greater(sources, 0, $"Нет здания добычи для {type}");
        }

        Assert.AreEqual(2, layout.Buildings.Count(b => b.kind == BuildingKind.Economy && b.resource == ResourceType.Food),
            "Еду добывают два здания: охотничьи угодья и ферма");

        // Улучшение тратит ресурс эпохи
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        var flint = _base.Bank[ResourceType.Flint];
        var price = ResourceUtility.PriceOf(Barracks.tiers[1]);
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Assert.AreEqual(1, BarracksState.Tier);
        Assert.AreEqual(flint - price.Amount(ResourceType.Flint), _base.Bank[ResourceType.Flint]);

        // Без ресурса эпохи улучшить нельзя
        _base.Bank[ResourceType.Flint] = 0;
        Run(new UpgradeBuildingCommand(Team.Left, Barracks.id));
        Assert.AreEqual(1, BarracksState.Tier);
    }
}
