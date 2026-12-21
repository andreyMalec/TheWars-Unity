using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/**
 * Инструменты саппортов: лечение заклинанием, событие начала боя, призыв,
 * отбрасывание и цель "самый раненый союзник".
 */
public sealed class SupportToolsTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;
    private Simulation _sim;
    private Frame Fr => _sim.Frame;
    private UnitConfig _shop;

    [SetUp]
    public void SetUp() {
        _db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        _db.RebuildCache();
        _sim = new Simulation(_db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = _sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            _sim.Frame.AddBase(new BaseState {
                Id = Fr.GenerateEntityId(),
                Team = (Team)i,
                ConfigId = config.id,
                Position = _sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth,
                MaxHealth = config.startHealth,
                Epoch = _db.Epoches[0],
                Slots = new Slot[0],
            });
        }

        _shop = _db.GetConfig<UnitConfig>(_db.Epoches[0], EntityType.Type1);
        Assert.IsNotNull(_shop, "Нет юнита Type1 в первой эпохе");
    }

    [TearDown]
    public void TearDown() {
        // Сбрасываем конфиги, зарегистрированные тестом
        _db.RebuildCache();
    }

    private static T Registered<T>(ConfigDatabase db, T config) where T : ScriptableObject, EntityConfig {
        typeof(T).GetProperty("id")?.SetValue(config, ConfigId.ForObject(config));
        db.RegisterRuntime(config);
        return config;
    }

    private UnitConfig UnitWith(params AbilityConfig[] abilities) {
        var config = Object.Instantiate(_shop);
        config.name = "Test " + _shop.name;
        config.abilityConfigs = abilities;
        return Registered(_db, config);
    }

    private static AbilityConfig Ability(AbilityTrigger trigger, AbilityAction action) {
        var ability = ScriptableObject.CreateInstance<AbilityConfig>();
        ability.name = action.GetType().Name;
        ability.trigger = trigger;
        ability.action = action;
        typeof(AbilityConfig).GetProperty("id")?.SetValue(ability, ConfigId.ForObject(ability));
        return ability;
    }

    private UnitState Spawn(UnitConfig config, Team team, int column) {
        var row = team == Team.Left ? _sim.Grid.Rows - 1 : 0;
        var unit = UnitDeployUtility.CreateUnit(Fr, team, config, new GridCoord(column, row));
        Fr.AddUnit(unit);
        return unit;
    }

    private void StartBattle() {
        _sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        _sim.Tick();
        Assert.IsTrue(Fr.IsBattlePhase);
    }

    private void Ticks(int count) {
        for (var i = 0; i < count; i++) _sim.Tick();
    }

    [Test]
    public void HealTargetsMostWoundedAlly() {
        var healer = Spawn(_shop, Team.Left, 0);
        var hurt = Spawn(_shop, Team.Left, 1);
        var scratched = Spawn(_shop, Team.Left, 2);
        hurt.Health = hurt.MaxHealth / 4;
        scratched.Health = scratched.MaxHealth - 1;

        var heal = ScriptableObject.CreateInstance<HealAction>();
        heal.amount = 10;
        heal.target = AbilityActionTarget.MostWoundedAlly;
        heal.allyRadius = 100f;
        heal.Execute(_sim, Fr, healer, null);

        Assert.AreEqual(hurt.MaxHealth / 4 + 10, hurt.Health);
        Assert.AreEqual(scratched.MaxHealth - 1, scratched.Health);
    }

    [Test]
    public void SpellHealsAlliesInRadius() {
        var ally = Spawn(_shop, Team.Left, 0);
        var enemy = Spawn(_shop, Team.Right, 0);
        StartBattle();

        var spell = ScriptableObject.CreateInstance<SpellConfig>();
        spell.name = "Test Heal Zone";
        spell.duration = 2f;
        spell.radius = 3f;
        spell.healPerPeriod = 10;
        spell.healPeriodSeconds = 0.25f;
        spell.healSide = AffectSide.Allies;
        Registered(_db, spell);

        ally.Health = 10;
        var enemyHealth = enemy.Health = enemy.MaxHealth / 2;
        _sim.SpellSpawnRequests.Enqueue(new SpellSpawnRequest {
            Team = Team.Left, SpellConfigId = spell.id, Position = ally.Position, Direction = Vector2.right,
            SourceEntityId = ally.Id,
        });

        // Спелл стоит на месте, а союзник может уйти: проверяем первые ~0.5 c
        Ticks(Simulation.TickRate / 2);
        Assert.Greater(ally.Health, 10, "Союзник в зоне лечится");
        Assert.LessOrEqual(enemy.Health, enemyHealth, "Враг не лечится");
    }

    [Test]
    public void BattleStartSummonsTemporaryUnitsWithoutRewards() {
        var minion = Object.Instantiate(_shop);
        minion.name = "Test Minion";
        minion.summonOnly = true;
        Registered(_db, minion);

        var summon = ScriptableObject.CreateInstance<SummonAction>();
        summon.unit = minion;
        summon.count = 2;
        var trigger = ScriptableObject.CreateInstance<EventAbilityTrigger>();
        trigger.eventKind = AbilityEventKind.BattleStarted;
        var summoner = Spawn(UnitWith(Ability(trigger, summon)), Team.Left, 2);
        Spawn(_shop, Team.Right, 2);

        StartBattle();
        Ticks(2);
        var summoned = Fr.Units.Values.Where(u => u.SummonerId == summoner.Id).ToList();
        Assert.AreEqual(2, summoned.Count, "Призыв в начале боя");
        Assert.IsTrue(summoned.All(u => u.Temporary && u.IsAlive));

        // Событие начала боя приходит один раз
        Ticks(10);
        Assert.AreEqual(2, Fr.Units.Values.Count(u => u.SummonerId == summoner.Id));

        Fr.TryFindBaseByTeam(Team.Right, out var enemyBase);
        var reward = enemyBase.Resources;
        var corpses = Fr.Corpses.Count;
        foreach (var unit in summoned) unit.Health = 0;
        Ticks(2);
        Assert.AreEqual(reward, enemyBase.Resources, "За призванных нет награды");
        Assert.AreEqual(corpses, Fr.Corpses.Count, "Призванные не оставляют трупов");
    }

    [Test]
    public void KnockbackPushesEnemiesAway() {
        var caster = Spawn(_shop, Team.Left, 2);
        var enemy = Spawn(_shop, Team.Right, 2);
        StartBattle();

        enemy.Position = caster.Position.Flat + new Vector2(0f, -1f);
        var before = (enemy.Position - caster.Position).magnitude;

        var knockback = ScriptableObject.CreateInstance<KnockbackAction>();
        knockback.radius = 3f;
        knockback.distance = 2f;
        knockback.durationSeconds = 0.2f;
        knockback.Execute(_sim, Fr, caster, null);
        Assert.Greater(enemy.KnockbackTicks, 0);

        var casterPosition = caster.Position;
        Ticks(SpellUtility.SecondsToTicks(0.2f));
        Assert.AreEqual(0, enemy.KnockbackTicks);
        var after = (enemy.Position - casterPosition).magnitude;
        Assert.Greater(after, before + 1.5f, $"Отброшен: {before:0.##} -> {after:0.##}");
    }
}
