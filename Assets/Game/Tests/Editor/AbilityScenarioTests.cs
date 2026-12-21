using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/**
 * Прогоняет тестовые сценарии (AbilityTestScenarios) через настоящую симуляцию без представления
 * и проверяет по логу SimLog, что нужные механики сработали. Полный лог каждого сценария
 * пишется в Temp/ClaudeAutomation/logs/<сценарий>.txt.
 */
public sealed class AbilityScenarioTests {
    private const string DatabasePath = "Assets/Config Database.asset";
    private const int MaxTicks = Simulation.TickRate * 40;

    // Для каждого сценария - подстроки, которые обязаны встретиться в логе
    private static readonly Dictionary<string, string[]> Expectations = new() {
        ["Ambush vs Parry"] = new[] { "Засада U Ambush", "(неотразимый)", "x2 крит" },
        ["Spiky vs Spiky"] = new[] { "Шипастый U Spiky", "Reflect U Spiky" },
        ["Frozen + Hunter shatter"] = new[] { "получил Frozen", "Охотник U Hunter", "лёд расколот" },
        ["Burning spreads on Oil"] = new[] { "получил Burning", "Горение [S Burning] перекидывается", "Burning [S Burning] x1" },
        ["Poison cloud on death"] = new[] { "получил Poisoned", "умер отравленным", "Спелл SP Poison Cloud" },
        ["Carapace cleanses"] = new[] { "Панцирь U Carapace#", ": удар 1/4", "сброшено отрицательных эффектов: 2" },
        ["Break vs Shielded"] = new[] { "получил Break", "сломлен: отключено" },
        ["Inspired steals"] = new[] { "Вдохновлённый U Inspired", "забирает у" },
        ["Corpse eater"] = new[] { "U CorpseEater#", "(поглощение)", "Пожиратель трупов U CorpseEater", "лечится на" },
        ["Resurrecter"] = new[] {
            "U Resurrecter#", "(воскрешение)", "Воскрешатель U Resurrecter", "воскресил", "способность A EnemyAppeared сработала",
        },
        ["Corpse priority"] = new[] {
            "(поглощение)", "(пересечение)", "(воскрешение)", "Пожиратель трупов U CorpseEater",
            "способность A Marauder сработала", "воскресил", "возвращается к бою",
        },
        ["Legion"] = new[] { "Легионер U Legionnaire", "-> 2" },
        ["Executioner + Chaotic + HeavyHitter"] = new[] { "Палач U Executioner", "хаос", "Тяжёлый удар U HeavyHitter" },
        ["Linked + Vulnerable + DyingStrike"] = new[] {
            "получил Linked", "Связь [S Linked]", "получил Vulnerable", "множитель входящего урона", "Предсмертный удар",
        },
        ["Sleep + DOT"] = new[] { "получил Sleep", "получил DamageOverTime", "проснулся" },
        ["Fear + Bleed"] = new[] { "получил Fear", "получил Bleed", "Bleed [S Bleed] x1" },
        ["Charm"] = new[] { "получил Charm", "очарован" },
        ["Confusion"] = new[] { "получил Confusion", "в замешательстве" },
        ["Control basics"] = new[] { "получил Stun", "получил StatModifier [S Slow]", "получил Marked" },
        ["Status triggers"] = new[] {
            "способность A Tricky сработала", "способность A Berserk сработала",
            "способность A SpecialBody сработала", "способность A Impenetrable сработала",
            "U Impenetrable#", "множитель входящего урона x0.5",
        },
        ["Rage + Marauder"] = new[] { "способность A Rage сработала", "(пересечение)", "способность A Marauder сработала" },
        ["Event triggers"] = new[] {
            "способность A Caster сработала", "Спелл SP Caster Bolt", "способность A Collision сработала",
            "способность A TargetChange сработала", "способность A KillThreshold сработала",
            "способность A CorpseAppeared сработала",
        },
        ["Condition triggers"] = new[] {
            "способность A Alone сработала", "способность A Superiority сработала", "способность A AllyPassing сработала",
        },
        ["Defender + Flying + Invisible"] = new[] { "-> U Defender", "выходит из невидимости" },
        ["Evasive vs Archers"] = new[] { "отменён: Evade" },
    };

    private static IEnumerable<string> ScenarioNames() {
        return AbilityTestScenarios.All.Select(s => s.Name);
    }

    [Test]
    public void EveryScenarioHasExpectations() {
        foreach (var name in ScenarioNames()) {
            Assert.IsTrue(Expectations.ContainsKey(name), $"Нет ожиданий для сценария {name}");
        }
    }

    [TestCaseSource(nameof(ScenarioNames))]
    public void Scenario(string name) {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        Assert.IsNotNull(db, "Config Database не найден");
        db.RebuildCache();

        var lines = new List<string>();
        // Числа в логе в инвариантной культуре (в русской локали было бы x0,5)
        var previousCulture = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var previousConsole = SimLog.WriteToConsole;
        SimLog.WriteToConsole = false;
        SimLog.Capture = (_, line) => lines.Add(line);

        try {
            var sim = new Simulation(db, Simulation.TickRate);
            SimLog.Frame = sim.Frame;
            CreateBases(sim, db);

            var missing = AbilityTestScenarios.Start(sim, db, AbilityTestScenarios.Find(name));
            Assert.IsEmpty(missing, "Не найдены юниты (запустите генератор ассетов): " + string.Join(", ", missing));

            var started = false;
            for (var i = 0; i < MaxTicks; i++) {
                sim.Tick();
                if (sim.Frame.IsBattlePhase) {
                    started = true;
                    CheckInvariants(sim.Frame);
                } else if (started) {
                    break;
                }
            }

            Assert.IsTrue(started, "Бой не начался");
        } finally {
            SimLog.Capture = null;
            SimLog.WriteToConsole = previousConsole;
            System.Threading.Thread.CurrentThread.CurrentCulture = previousCulture;
            WriteLog(name, lines);
        }

        var absent = Expectations[name].Where(e => !lines.Any(l => l.Contains(e))).ToList();
        Assert.IsEmpty(absent,
            $"В логе сценария '{name}' нет: \n  {string.Join("\n  ", absent)}\n(лог: Temp/ClaudeAutomation/logs)");
    }

    private static void CheckInvariants(Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            Assert.LessOrEqual(unit.Health, unit.MaxHealth, $"{SimLog.Name(unit)}: здоровье больше максимума");
            if (unit.IsAlive) {
                Assert.GreaterOrEqual(unit.Stats.Get(StatType.DamageTaken), 0f);
            }
        }
    }

    private static void CreateBases(Simulation sim, ConfigDatabase db) {
        var grid = sim.Grid;
        for (var i = 0; i < 2; i++) {
            var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
            var state = new BaseState {
                Id = sim.Frame.GenerateEntityId(),
                Team = (Team)i,
                ConfigId = config.id,
                Position = grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth,
                MaxHealth = config.startHealth,
                Epoch = db.Epoches[0],
                Resources = config.startResources,
                ResourcesToUpgrade = config.upgradeCost,
                Slots = new Slot[config.slotPositions.Length],
            };
            for (var j = 0; j < state.Slots.Length; j++) state.Slots[j] = new Slot();
            if (state.Slots.Length > 0) state.Slots[0].IsActive = true;
            sim.Frame.AddBase(state);
        }
    }

    private static void WriteLog(string name, List<string> lines) {
        var dir = "Temp/ClaudeAutomation/logs";
        Directory.CreateDirectory(dir);
        var safe = new StringBuilder();
        foreach (var c in name) safe.Append(char.IsLetterOrDigit(c) ? c : '_');
        File.WriteAllLines(Path.Combine(dir, safe + ".txt"), lines);
    }
}
