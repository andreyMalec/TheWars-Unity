using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/** Минимальный ИИ: экономика, армия, расстановка по ролям, без турелей, детерминированно. */
public sealed class AiTests {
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

    private Simulation CreateSim() {
        var sim = new Simulation(_db, Simulation.TickRate);
        SimLog.Frame = sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            sim.Frame.AddBase(new BaseState {
                Id = sim.Frame.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth, MaxHealth = config.startHealth, Epoch = _db.Epoches[0],
                Resources = config.startResources, ResourcesToUpgrade = config.upgradeCost,
                Slots = new Slot[config.slotPositions.Length].Select(_ => new Slot()).ToArray(),
            });
        }

        return sim;
    }

    /** Раунд: ИИ закупается, игрок (без армии) начинает бой, бой идёт до конца. */
    private static void PlayRound(Simulation sim) {
        for (var i = 0; i < Simulation.TickRate * 3; i++) sim.Tick();
        sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        sim.Tick();
        for (var i = 0; i < Simulation.TickRate * 40 && sim.Frame.IsBattlePhase; i++) sim.Tick();
        Assert.IsTrue(sim.Frame.IsBuyPhase, "Бой не закончился");
    }

    private static BaseState AiBase(Simulation sim) {
        sim.Frame.TryFindBaseByTeam(AISystem.AiTeam, out var baseState);
        return baseState;
    }

    private static string Describe(Simulation sim) {
        var ai = AiBase(sim);
        var fr = sim.Frame;
        var sb = new StringBuilder();
        sb.Append($"epoch={ai.Epoch.name} collected={ai.ResourcesCollected} bank=");
        for (var r = 0; r < ResourceBank.Count; r++) sb.Append($"{(ResourceType)r}:{ai.Bank[(ResourceType)r]} ");
        sb.Append(" buildings=");
        foreach (var b in fr.Layout.Buildings) {
            var st = BuildingUtility.StateOf(ai, b);
            if (st.IsBuilt) sb.Append($"{b.name}:T{st.Tier} ");
        }

        sb.Append($" last='{AISystem.LastDecision}' reserve='{AISystem.LastReserve}'");
        sb.Append(" units=");
        foreach (var u in fr.Units.Values.Where(u => u.IsAlive && u.Team == AISystem.AiTeam)) {
            sb.Append(fr.FindConfig<UnitConfig>(u.ConfigId).name).Append(' ');
        }

        return sb.ToString();
    }

    [Test]
    public void BuildsEconomyAndArmyWithoutTurrets() {
        var sim = CreateSim();
        var log = new StringBuilder();
        for (var round = 0; round < 6; round++) {
            PlayRound(sim);
            log.AppendLine($"round {round}: {Describe(sim)}");
        }

        System.IO.File.WriteAllText("Temp/ClaudeAutomation/ai.txt", log.ToString());
        for (var i = 0; i < Simulation.TickRate * 3; i++) sim.Tick();

        var ai = AiBase(sim);
        var fr = sim.Frame;
        var food = fr.Layout.Buildings.Where(b => b.kind == BuildingKind.Economy && b.resource == ResourceType.Food);
        Assert.IsTrue(food.Any(b => BuildingUtility.StateOf(ai, b).IsBuilt), "Нет добычи еды");
        Assert.IsTrue(BuildingUtility.StateOf(ai, fr.Layout.FindUnitBuilding(EntityType.Type1)).IsBuilt, "Нет казармы пехоты");
        // Докупку ИИ не включает: она съедает доход раньше решений ИИ
        Assert.IsFalse(BuildingUtility.StateOf(ai, fr.Layout.FindUnitBuilding(EntityType.Type1)).AutoRebuy, "ИИ не включает докупку");

        var army = fr.Units.Values.Count(u => u.IsAlive && u.Team == AISystem.AiTeam);
        Assert.GreaterOrEqual(army, 3, "Слишком маленькая армия");
        Assert.AreEqual(0, fr.Turrets.Count, "ИИ не должен строить турели");
        Assert.IsTrue(ai.Hand.IsEmpty, "Всё из руки должно быть выставлено");
        var towers = fr.Layout.FindFirst(BuildingKind.Towers);
        if (towers != null) Assert.IsFalse(BuildingUtility.StateOf(ai, towers).IsBuilt, "Мастерская башен не нужна");
    }

    [Test]
    public void PlacesUnitsByRole() {
        var sim = CreateSim();
        // Запас ресурсов: ИИ сразу собирает разные роли
        sim.EnqueueCommand(new DebugAddResourcesCommand(AISystem.AiTeam, 300));
        for (var round = 0; round < 6; round++) PlayRound(sim);
        for (var i = 0; i < Simulation.TickRate * 3; i++) sim.Tick();

        var fr = sim.Frame;
        var units = fr.Units.Values.Where(u => u.IsAlive && u.Team == AISystem.AiTeam).ToList();
        var front = units.Where(u => fr.FindConfig<UnitConfig>(u.ConfigId).attackType == UnitAttackType.Melee).ToList();
        var back = units.Where(u => fr.FindConfig<UnitConfig>(u.ConfigId).attackType == UnitAttackType.Ranged).ToList();
        if (front.Count == 0 || back.Count == 0) Assert.Ignore("Нужны и ближники, и стрелки");

        var frontRow = front.Average(u => AISystem.DistanceToFront(fr.Grid, u.HomeCell.Row));
        var backRow = back.Average(u => AISystem.DistanceToFront(fr.Grid, u.HomeCell.Row));
        Assert.Less(frontRow, backRow, "Ближники должны стоять ближе к фронту, чем стрелки");
    }

    /** Сумма уровней экономических зданий (построено = 1, каждый тир +1). */
    private static int EconomyLevel(Simulation sim) {
        var ai = AiBase(sim);
        return sim.Frame.Layout.Buildings.Where(b => b.kind == BuildingKind.Economy)
            .Sum(b => BuildingUtility.StateOf(ai, b).Tier + 1);
    }

    [Test]
    public void PrioritizesEconomyAndSavesForBuildings() {
        var sim = CreateSim();
        var saved = false;
        for (var round = 0; round < 6; round++) {
            PlayRound(sim);
            // Копил: после закупки осталась еда, хотя армия на безопасном минимуме
            for (var i = 0; i < Simulation.TickRate * 3; i++) sim.Tick();
            if (AiBase(sim).Resources >= 20) saved = true;
        }

        Assert.GreaterOrEqual(EconomyLevel(sim), 5, "Экономика должна расти в первую очередь");
        Assert.IsTrue(saved, "ИИ должен уметь копить на здание, пропуская покупки");
        Assert.GreaterOrEqual(sim.Frame.Units.Values.Count(u => u.IsAlive && u.Team == AISystem.AiTeam), 3,
            "Безопасный минимум армии");
    }

    [Test]
    public void RoundCounterGrowsAfterEachBattle() {
        var sim = CreateSim();
        Assert.AreEqual(1, sim.Frame.Round);
        PlayRound(sim);
        PlayRound(sim);
        Assert.AreEqual(3, sim.Frame.Round);
    }

    [Test]
    public void IsDeterministic() {
        string Run() {
            var sim = CreateSim();
            for (var round = 0; round < 4; round++) PlayRound(sim);
            var sb = new StringBuilder();
            var ai = AiBase(sim);
            sb.Append(ai.Resources).Append('|').Append(ai.Epoch.name).Append('|');
            foreach (var unit in sim.Frame.Units.Values.Where(u => u.IsAlive && u.Team == AISystem.AiTeam)
                         .OrderBy(u => u.HomeCell.Row).ThenBy(u => u.HomeCell.Column)) {
                sb.Append(sim.Frame.FindConfig<UnitConfig>(unit.ConfigId).name).Append(unit.HomeCell).Append(';');
            }

            foreach (var pair in ai.Buildings.OrderBy(p => p.Key.Value)) sb.Append(pair.Value.Tier).Append(',');
            return sb.ToString();
        }

        Assert.AreEqual(Run(), Run());
    }
}
