using NUnit.Framework;
using UnityEditor;

/** Конфиги баз: есть на первые 4 эпохи, здоровье и доход растут, целая база остаётся целой при смене эпохи. */
public sealed class BaseBalanceTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    [Test]
    public void EpochUpgradesKeepFullHealthAndGrowEconomy() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        db.RebuildCache();
        var sim = new Simulation(db, Simulation.TickRate) { AiAutoPlay = false };
        var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
        var baseState = new BaseState {
            Id = sim.Frame.GenerateEntityId(), Team = Team.Left, ConfigId = config.id,
            Position = sim.Grid.GetBasePosition(Team.Left, BaseBoundsUtility.GetRadius(config)),
            Health = config.startHealth, MaxHealth = config.startHealth, Epoch = db.Epoches[0],
            Resources = config.startResources, ResourcesToUpgrade = config.upgradeCost, Slots = new Slot[0],
        };
        sim.Frame.AddBase(baseState);

        var previous = config;
        for (var epoch = 1; epoch < 4; epoch++) {
            var next = db.GetConfig<BaseConfig>(db.Epoches[epoch], EntityType.Type1);
            Assert.IsNotNull(next, $"Нет конфига базы для эпохи {epoch + 1}");
            Assert.Greater(next.startHealth, previous.startHealth, "Здоровье базы растёт с эпохой");
            Assert.Greater(next.incomePerPhase, previous.incomePerPhase, "Доход растёт с эпохой");
            Assert.Greater(next.upgradeCost, previous.upgradeCost, "Порог эпохи растёт (накопленная еда)");

            baseState.ResourcesCollected = previous.upgradeCost;
            sim.EnqueueCommand(new UpgradeBaseCommand(Team.Left));
            sim.Tick();

            Assert.AreEqual(db.Epoches[epoch], baseState.Epoch);
            Assert.AreEqual(next.startHealth, baseState.MaxHealth);
            Assert.AreEqual(baseState.MaxHealth, baseState.Health, "Целая база остаётся целой");
            previous = next;
        }

        db.RebuildCache();
    }
}
