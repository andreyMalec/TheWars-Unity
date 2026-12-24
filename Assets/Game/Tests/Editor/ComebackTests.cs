using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/** Камбэк: за юнита более богатого противника награда больше, более бедного — меньше. */
public sealed class ComebackTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    [Test]
    public void MultiplierFavorsPoorerSide() {
        var world = default(World);
        Assert.AreEqual(1f, EconomyUtility.ComebackMultiplier(world, 500, 500), 0.001f, "Равные — x1");
        Assert.Greater(EconomyUtility.ComebackMultiplier(world, 200, 1000), 1f, "Бедный убивает богатого — больше");
        Assert.Less(EconomyUtility.ComebackMultiplier(world, 1000, 200), 1f, "Богатый убивает бедного — меньше");
        Assert.AreEqual(EconomyUtility.DefaultComebackMax, EconomyUtility.ComebackMultiplier(world, 0, 100000), 0.001f);
        Assert.AreEqual(EconomyUtility.DefaultComebackMin, EconomyUtility.ComebackMultiplier(world, 100000, 0), 0.001f);
    }

    [Test]
    public void IncomeBonusOnlyForPoorerSide() {
        var world = default(World);
        Assert.AreEqual(0f, EconomyUtility.ComebackIncomeBonus(world, 500, 500), 0.001f, "Равные — без надбавки");
        Assert.AreEqual(0f, EconomyUtility.ComebackIncomeBonus(world, 1000, 200), 0.001f, "Богатому — без надбавки");
        Assert.Greater(EconomyUtility.ComebackIncomeBonus(world, 200, 1000), 0f, "Бедному — надбавка");
        Assert.AreEqual(EconomyUtility.DefaultComebackIncomeMax, EconomyUtility.ComebackIncomeBonus(world, 0, 100000), 0.001f);
    }

    [Test]
    public void KillRewardUsesComeback() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        db.RebuildCache();
        var sim = new Simulation(db, Simulation.TickRate) { AiAutoPlay = false };
        var fr = sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
            fr.AddBase(new BaseState {
                Id = fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = 100000, MaxHealth = 100000, Epoch = db.Epoches[0], Slots = new Slot[0],
            });
        }

        fr.TryFindBaseByTeam(Team.Left, out var rich);
        fr.TryFindBaseByTeam(Team.Right, out var poor);
        rich.Resources = 2000;
        poor.Resources = 0;

        var unitConfig = db.GetConfig<UnitConfig>(db.Epoches[0], EntityType.Type1);
        var richUnit = UnitDeployUtility.CreateUnit(fr, Team.Left, unitConfig, new GridCoord(0, sim.Grid.Rows - 1));
        var poorUnit = UnitDeployUtility.CreateUnit(fr, Team.Right, unitConfig, new GridCoord(0, 0));
        fr.AddUnit(richUnit);
        fr.AddUnit(poorUnit);
        // Запасные юниты: бой не должен закончиться (иначе к награде добавится доход за раунд)
        fr.AddUnit(UnitDeployUtility.CreateUnit(fr, Team.Left, unitConfig, new GridCoord(5, sim.Grid.Rows - 1)));
        fr.AddUnit(UnitDeployUtility.CreateUnit(fr, Team.Right, unitConfig, new GridCoord(5, 0)));
        sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        sim.Tick();

        // Бедный убивает юнита богатого
        var poorBefore = poor.Resources;
        richUnit.Health = 0;
        sim.Tick();
        sim.Tick();
        var poorReward = poor.Resources - poorBefore;

        // Богатый убивает юнита бедного
        var richBefore = rich.Resources;
        poorUnit.Health = 0;
        sim.Tick();
        sim.Tick();
        Assert.IsTrue(fr.IsBattlePhase);
        var richReward = rich.Resources - richBefore;

        db.RebuildCache();
        Assert.Greater(poorReward, unitConfig.cost, "Бедный получает больше цены юнита");
        Assert.Less(richReward, unitConfig.cost, "Богатый получает меньше цены юнита");
    }
}
