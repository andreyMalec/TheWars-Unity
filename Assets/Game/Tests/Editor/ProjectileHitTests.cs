using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/** Обычный снаряд бьёт только цель и пролетает сквозь остальных; пробивающий и бумеранг — по всем на пути. */
public sealed class ProjectileHitTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    private ConfigDatabase _db;
    private Simulation _sim;
    private Frame Fr => _sim.Frame;

    [SetUp]
    public void SetUp() {
        _db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        _db.RebuildCache();
        _sim = new Simulation(_db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = _sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = _db.GetConfig<BaseConfig>(_db.Epoches[0], EntityType.Type1);
            Fr.AddBase(new BaseState {
                Id = Fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = _sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = 100000, MaxHealth = 100000, Epoch = _db.Epoches[0], Slots = new Slot[0],
            });
        }
    }

    [TearDown]
    public void TearDown() => _db.RebuildCache();

    [TestCase(0, 0f, false)]
    [TestCase(1, 0f, true)]
    [TestCase(0, 50f, true)]
    public void BystanderHitOnlyByPiercingOrBoomerang(int pierce, float boomerang, bool expectBystanderHit) {
        var projectileConfig = ScriptableObject.CreateInstance<ProjectileConfig>();
        projectileConfig.name = "Test Projectile";
        projectileConfig.type = ProjectileType.Linear;
        projectileConfig.speed = 0.01f;
        projectileConfig.radius = 0.3f;
        projectileConfig.pierceCount = pierce;
        projectileConfig.pierceDamageMultiplier = 1f;
        projectileConfig.boomerangDistance = boomerang;
        typeof(ProjectileConfig).GetProperty("id")?.SetValue(projectileConfig, ConfigId.ForObject(projectileConfig));
        _db.RegisterRuntime(projectileConfig);

        var unitConfig = _db.GetConfig<UnitConfig>(_db.Epoches[0], EntityType.Type1);
        var shooter = UnitDeployUtility.CreateUnit(Fr, Team.Left, unitConfig, new GridCoord(0, _sim.Grid.Rows - 1));
        var bystander = UnitDeployUtility.CreateUnit(Fr, Team.Right, unitConfig, new GridCoord(2, 2));
        var target = UnitDeployUtility.CreateUnit(Fr, Team.Right, unitConfig, new GridCoord(2, 0));
        Fr.AddUnit(shooter);
        Fr.AddUnit(bystander);
        Fr.AddUnit(target);
        _sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        _sim.Tick();

        var bystanderHealth = bystander.Health;
        var direction = (target.Position.Flat - bystander.Position.Flat).normalized;
        Fr.AddProjectile(new ProjectileState {
            Id = Fr.GenerateEntityId(), ConfigId = projectileConfig.id, Team = Team.Left,
            SourceEntityId = shooter.Id, TargetEntityId = target.Id, Damage = 5f,
            Position = bystander.Position, Direction = direction, Speed = projectileConfig.speed,
            Type = ProjectileType.Linear, HitsRemaining = 1 + pierce,
        });
        _sim.Tick();

        if (expectBystanderHit) {
            Assert.Less(bystander.Health, bystanderHealth, "Пробивающий/бумеранг должен задеть юнита на пути");
        } else {
            Assert.AreEqual(bystanderHealth, bystander.Health, "Обычный снаряд пролетает сквозь не-цель");
        }
    }
}
