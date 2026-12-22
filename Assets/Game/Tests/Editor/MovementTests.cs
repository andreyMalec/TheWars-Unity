using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/**
 * Регрессия: юниты, идущие в одну точку (центр вражеской базы), сходились плечом к плечу
 * и замирали до конца раунда. Теперь они скользят вдоль соседа и доходят до базы.
 */
public sealed class MovementTests {
    [Test]
    public void UnitsWalkingSideBySideReachEnemyBase() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>("Assets/Config Database.asset");
        db.RebuildCache(false);
        var sim = new Simulation(db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = sim.Frame;
        var fr = sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
            fr.AddBase(new BaseState {
                Id = fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth, MaxHealth = config.startHealth, Epoch = db.Epoches[0], Slots = new Slot[0],
            });
        }

        var clubman = db.GetConfig<UnitConfig>(db.Epoches[0], EntityType.Type1);
        foreach (var column in new[] { 2, 3, 1 }) {
            fr.AddUnit(UnitDeployUtility.CreateUnit(fr, Team.Right, clubman, new GridCoord(column, 4)));
        }

        fr.TryFindBaseByTeam(Team.Left, out var target);
        var sb = new StringBuilder();
        sb.AppendLine($"clubman radius={clubman.movementCenter.x} melee={clubman.attackRangeMelee} baseR={BaseBoundsUtility.GetRadius(db.GetConfig<BaseConfig>(target.ConfigId))} base={target.Position}");
        sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        for (var t = 0; t < Simulation.TickRate * 32; t++) {
            sim.Tick();
            if (t % 60 == 0) {
                sb.Append($"t={t / 60}s baseHP={target.Health} ");
                foreach (var u in fr.Units.Values) {
                    sb.Append($"[#{u.Id} {u.Position.Flat.x:0.0},{u.Position.Flat.y:0.0} tgt={u.TargetEntityId} mv={u.IsMoving} atk={u.Attack.IsAttacking(fr)}] ");
                }
                sb.AppendLine();
            }
            if (!fr.IsBattlePhase) { sb.AppendLine($"battle ended at {t / 60f:0.0}s"); break; }
        }

        db.RebuildCache();
        Assert.Less(target.Health, target.MaxHealth, "Юниты не дошли до базы:\n" + sb);
    }

    /** Дальнобойный не подходит к цели ближе дальности атаки — стреляет с места. */
    [Test]
    public void RangedUnitKeepsDistance() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>("Assets/Config Database.asset");
        db.RebuildCache(false);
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

        var ranged = db.All<UnitConfig>().First(c =>
            c.epoch != null && !c.summonOnly && c.attackType == UnitAttackType.Ranged && c.attackRangeRanged > 1f);
        var shooter = UnitDeployUtility.CreateUnit(fr, Team.Left, ranged, new GridCoord(2, sim.Grid.Rows - 1));
        fr.AddUnit(shooter);
        // Цель — пехотинец противника, которого держим на месте
        var dummyConfig = db.GetConfig<UnitConfig>(db.Epoches[0], EntityType.Type1);
        var dummy = UnitDeployUtility.CreateUnit(fr, Team.Right, dummyConfig, new GridCoord(2, 0));
        fr.AddUnit(dummy);
        var dummyPosition = dummy.Position;
        sim.EnqueueCommand(new StartBattleCommand(Team.Left));

        var minDistance = float.MaxValue;
        var shots = 0;
        var log = new StringBuilder();
        for (var t = 0; t < Simulation.TickRate * 15; t++) {
            sim.Tick();
            if (!fr.IsBattlePhase) break;
            // Цель бессмертна и прибита к месту
            dummy.Health = dummy.MaxHealth;
            dummy.Position = dummyPosition;
            if (!dummy.IsAlive) break;
            if (shooter.TargetEntityId == dummy.Id) {
                var reach = ranged.attackRangeRanged + fr.GetEntityRadius(dummy.Id);
                minDistance = Mathf.Min(minDistance, (shooter.Position.Flat - dummy.Position.Flat).magnitude - reach);
            }

            if (shooter.Attack.IsAttacking(fr)) shots++;
            if (t % 30 == 0) log.AppendLine($"t={t} sh={shooter.Position.Flat} tgt={shooter.TargetEntityId} dummy#{dummy.Id}={dummy.Position.Flat} mv={shooter.IsMoving} alive={shooter.IsAlive}");
        }

        db.RebuildCache();
        Assert.Greater(shots, 0, $"{ranged.name} не стрелял (range={ranged.attackRangeRanged})\n" + log);
        Assert.Greater(minDistance, -0.2f, $"{ranged.name} подошёл ближе дальности на {-minDistance:0.00}");
    }
}
