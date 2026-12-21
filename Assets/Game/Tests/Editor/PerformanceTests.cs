using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/** Нагрузочный прогон: большой бой, время тика по системам (пишется в Temp/ClaudeAutomation/perf.txt). */
public sealed class PerformanceTests {
    private const string DatabasePath = "Assets/Config Database.asset";

    [Test]
    public void BigBattleTickTime([Values(20, 40, 80)] int unitsPerSide, [Values(false, true)] bool logging) {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        db.RebuildCache(false);
        var previousEnabled = SimLog.Enabled;
        var previousConsole = SimLog.WriteToConsole;
        SimLog.Enabled = logging;
        SimLog.WriteToConsole = false;
        try {
            var lines = 0;
            SimLog.Capture = logging ? (_, _) => lines++ : null;
            var sim = new Simulation(db, Simulation.TickRate) { AiAutoPlay = false, CollectTimings = true };
            SimLog.Frame = sim.Frame;
            var fr = sim.Frame;
            for (var i = 0; i < 2; i++) {
                var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
                fr.AddBase(new BaseState {
                    Id = fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                    Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                    Health = 1000000, MaxHealth = 1000000, Epoch = db.Epoches[1], Slots = new Slot[0],
                });
            }

            // Юниты всех типов Античности, по нескольку на клетку (как при плотной расстановке)
            foreach (Team team in new[] { Team.Left, Team.Right }) {
                var cells = sim.Grid.GetTeamHalfCells(team).ToList();
                for (var n = 0; n < unitsPerSide; n++) {
                    var config = db.GetConfig<UnitConfig>(db.Epoches[1], (EntityType)(n % 4));
                    var unit = UnitDeployUtility.CreateUnit(fr, team, config, cells[n % cells.Count]);
                    unit.Position = unit.Position.Flat + new Vector2((n / cells.Count) * 0.7f, 0f);
                    fr.AddUnit(unit);
                }
            }

            sim.EnqueueCommand(new StartBattleCommand(Team.Left));
            const int ticks = Simulation.TickRate * 10;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var ran = 0;
            for (var i = 0; i < ticks; i++) {
                sim.Tick();
                ran++;
                if (!fr.IsBattlePhase && i > 0) break;
            }

            watch.Stop();
            var perTick = watch.Elapsed.TotalMilliseconds / ran;
            var sb = new StringBuilder();
            sb.AppendLine($"units/side={unitsPerSide} logging={logging} ticks={ran} avg={perTick:0.000} ms/tick, log lines/sec={lines * Simulation.TickRate / (float)ran:0}");
            foreach (var pair in sim.SystemMilliseconds.OrderByDescending(p => p.Value)) {
                sb.AppendLine($"  {pair.Key,-22} {pair.Value / ran:0.000} ms/tick");
            }

            System.IO.Directory.CreateDirectory("Temp/ClaudeAutomation");
            System.IO.File.AppendAllText("Temp/ClaudeAutomation/perf.txt", sb.ToString());
            Debug.Log(sb.ToString());
        } finally {
            SimLog.Capture = null;
            SimLog.Enabled = previousEnabled;
            SimLog.WriteToConsole = previousConsole;
            db.RebuildCache();
        }
    }
}
