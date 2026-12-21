using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/** Игровой набор юнитов первых 4 эпох: состав магазина, цены и боевой прогон без ошибок. */
public sealed class RosterTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;

    [SetUp]
    public void SetUp() {
        _db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        _db.RebuildCache(false);
    }

    [TearDown]
    public void TearDown() {
        _db.RebuildCache();
    }

    private UnitConfig ShopUnit(int epoch, EntityType type) => _db.GetConfig<UnitConfig>(_db.Epoches[epoch], type);

    [Test]
    public void EveryEpochHasFourUnitsWithInfantryAndRanged([Values(0, 1, 2, 3)] int epoch) {
        for (var t = 0; t < 4; t++) {
            var unit = ShopUnit(epoch, (EntityType)t);
            Assert.IsNotNull(unit, $"Эпоха {epoch + 1}: нет юнита {(EntityType)t}");
            Assert.IsFalse(string.IsNullOrEmpty(unit.displayName), $"{unit.name}: нет названия");
            Assert.IsFalse(string.IsNullOrEmpty(unit.description), $"{unit.name}: нет описания");
            Assert.IsFalse(unit.summonOnly);

            // Цена: еда + ресурсы текущей или прошлых эпох
            foreach (var extra in unit.extraCost ?? new ResourceAmount[0]) {
                Assert.LessOrEqual(ResourceUtility.EpochIndex(extra.type), epoch,
                    $"{unit.name}: ресурс {extra.type} из будущей эпохи");
            }
        }

        Assert.AreEqual(UnitAttackType.Melee, ShopUnit(epoch, EntityType.Type1).attackType, "Type1 — пехота");
        Assert.AreEqual(UnitAttackType.Ranged, ShopUnit(epoch, EntityType.Type2).attackType, "Type2 — дальний бой");
    }

    [Test]
    public void EpochBattleRunsWithoutErrors([Values(0, 1, 2, 3)] int epoch) {
        var sim = new Simulation(_db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = sim.Frame;
        var fr = sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            fr.AddBase(new BaseState {
                Id = fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth * 10, MaxHealth = config.startHealth * 10,
                Epoch = _db.Epoches[epoch], Slots = new Slot[0],
            });
        }

        // Обе стороны: пехота и тяжёлый спереди, стрелок и специалист сзади
        foreach (Team team in new[] { Team.Left, Team.Right }) {
            var front = team == Team.Left ? sim.Grid.Rows - sim.Grid.LeftHalfRows : sim.Grid.Rows - sim.Grid.LeftHalfRows - 1;
            var back = team == Team.Left ? sim.Grid.Rows - 1 : 0;
            Place(fr, team, ShopUnit(epoch, EntityType.Type1), new GridCoord(1, front));
            Place(fr, team, ShopUnit(epoch, EntityType.Type3), new GridCoord(3, front));
            Place(fr, team, ShopUnit(epoch, EntityType.Type2), new GridCoord(1, back));
            Place(fr, team, ShopUnit(epoch, EntityType.Type4), new GridCoord(3, back));
        }

        sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        var summoned = 0;
        var started = false;
        for (var i = 0; i < Simulation.TickRate * 40; i++) {
            sim.Tick();
            if (fr.IsBattlePhase) {
                started = true;
                summoned = Mathf.Max(summoned, fr.Units.Values.Count(u => u.IsSummoned && u.IsAlive));
                foreach (var unit in fr.Units.Values) {
                    Assert.LessOrEqual(unit.Health, unit.MaxHealth);
                }
            } else if (started) {
                break;
            }
        }

        Assert.IsTrue(started, "Бой не начался");
        if (epoch == 2) Assert.Greater(summoned, 0, "Осадная башня не призвала ополченцев");
    }

    private static void Place(Frame fr, Team team, UnitConfig config, GridCoord cell) {
        fr.AddUnit(UnitDeployUtility.CreateUnit(fr, team, config, cell));
    }
}
