using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/**
 * Симуляция ИИ против ИИ без сцены: раунд = закупка (оба ИИ) + бой до конца.
 * Отчёт по раундам: эпоха, прогресс эпохи, стройки за раунд, банк, армия, HP баз.
 * Итог: на каком раунде каждая сторона перешла в новую эпоху и доля раундов со стройкой.
 * Запуск: меню TheWars/Simulate AI vs AI или ClaudeAutomation "aivsai [раундов]".
 */
public static class AiVsAiSimulator {
    private const string DatabasePath = "Assets/Config Database.asset";
    // Сколько длится закупка (ИИ принимает решение раз в 2 тика — хватает с запасом)
    private const int BuyTicks = Simulation.TickRate * 4;

    [MenuItem("TheWars/Simulate AI vs AI")]
    public static void RunFromMenu() {
        var report = Run(60);
        ClaudeAutomation.Write("aivsai.txt", report);
        Debug.Log(report);
    }

    public sealed class Summary {
        public readonly int[][] EpochRounds = { new int[8], new int[8] };
        public readonly int[] BuildRounds = new int[2];
        public readonly int[] BuildActions = new int[2];
        // Раунд, на котором база команды разрушена (-1 — выстояла); статистика стройки — до этого раунда
        public readonly int[] DefeatRound = { -1, -1 };
        public readonly int[] RoundsPlayed = new int[2];
        public int Rounds;
    }

    public static string Run(int rounds) {
        return Run(rounds, out _);
    }

    /**
     * Несколько партий: партия 0 — без изменений, в остальных одна из сторон получает немного еды на старте
     * (симуляция детерминирована, так видно разброс исходов). Итог — сводка по всем партиям.
     */
    public static string RunMatches(int rounds, int matches) {
        var head = new System.Text.StringBuilder();
        var details = new System.Text.StringBuilder();
        for (var m = 0; m < matches; m++) {
            var bonusTeam = m % 2;
            var bonus = m == 0 ? 0 : 5 * ((m + 1) / 2);
            var report = Run(rounds, out var summary, bonusTeam, bonus);
            head.AppendLine($"--- Партия {m + 1} (+{bonus} еды на старте у {(Team)bonusTeam}) ---");
            head.Append(report.Substring(0, report.IndexOf("\n\n", System.StringComparison.Ordinal) + 1));
            details.AppendLine($"===== Партия {m + 1} =====").Append(report);
        }

        return head + "\n" + details;
    }

    public static string Run(int rounds, out Summary summary, int bonusTeam = 0, int bonusFood = 0) {
        // Покупки и расстановка пишут Debug.Log со стектрейсом — без этого прогон в разы быстрее
        var logEnabled = Debug.unityLogger.logEnabled;
        Debug.unityLogger.logEnabled = false;
        try {
            return RunQuiet(rounds, out summary, bonusTeam, bonusFood);
        } finally {
            Debug.unityLogger.logEnabled = logEnabled;
        }
    }

    private static string RunQuiet(int rounds, out Summary summary, int bonusTeam, int bonusFood) {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        db.RebuildCache(false);
        var sim = new Simulation(db, Simulation.TickRate) { AiPlaysBothTeams = true };
        SimLog.Frame = sim.Frame;
        var fr = sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
            fr.AddBase(new BaseState {
                Id = fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = config.startHealth, MaxHealth = config.startHealth, Epoch = db.Epoches[0],
                Resources = config.startResources + (i == bonusTeam ? bonusFood : 0), ResourcesToUpgrade = config.upgradeCost,
                Slots = new Slot[config.slotPositions.Length].Select(_ => new Slot()).ToArray(),
            });
        }

        summary = new Summary();
        for (var t = 0; t < 2; t++) {
            for (var e = 0; e < summary.EpochRounds[t].Length; e++) summary.EpochRounds[t][e] = -1;
            summary.EpochRounds[t][0] = 1;
        }

        var sb = new StringBuilder();
        sb.AppendLine("round | team | epoch | collected/need | +built | bank | income | army | hand | baseHP | decision");
        var prevEpoch = new int[2];
        for (var round = 1; round <= rounds; round++) {
            var tiersBefore = new int[2];
            for (var t = 0; t < 2; t++) tiersBefore[t] = TierSum(fr, Base(fr, t));

            for (var i = 0; i < BuyTicks; i++) sim.Tick();

            for (var t = 0; t < 2; t++) {
                var b = Base(fr, t);
                var config = fr.FindConfig<BaseConfig>(b.ConfigId);
                var epoch = BuildingUtility.EpochIndex(fr, b.Epoch);
                if (epoch != prevEpoch[t]) {
                    summary.EpochRounds[t][epoch] = round;
                    prevEpoch[t] = epoch;
                }

                var built = TierSum(fr, b) - tiersBefore[t];
                if (summary.DefeatRound[t] < 0) {
                    summary.RoundsPlayed[t]++;
                    summary.BuildActions[t] += built;
                    if (built > 0) summary.BuildRounds[t]++;
                }
                sb.AppendLine($"{round,3} | {(Team)t,-5} | {epoch} | {b.ResourcesCollected,6}/{config.upgradeCost,-6} | {built,2} | " +
                              $"{Bank(b)} | {Income(fr, b)} | {Army(fr, (Team)t),5} | {b.Hand.Entries.Sum(h => h.Count),2} | " +
                              $"{b.Health,5} | {Decision(sim, (Team)t)}");
            }

            sim.EnqueueCommand(new StartBattleCommand(Team.Left));
            sim.Tick();
            for (var i = 0; i < Simulation.TickRate * 60 && fr.IsBattlePhase; i++) sim.Tick();
            summary.Rounds = round;
            for (var t = 0; t < 2; t++) {
                if (summary.DefeatRound[t] < 0 && Base(fr, t).Health <= 0) {
                    summary.DefeatRound[t] = round;
                    sb.AppendLine($"=== {(Team)t}: база разрушена в бою раунда {round} ===");
                }
            }
        }

        db.RebuildCache();
        var head = new StringBuilder();
        head.AppendLine($"AI vs AI, раундов: {rounds}");
        for (var t = 0; t < 2; t++) {
            head.Append($"{(Team)t}: эпохи на раундах ");
            for (var e = 0; e < summary.EpochRounds[t].Length && e < db.Epoches.Length; e++) {
                head.Append($"E{e}={summary.EpochRounds[t][e]} ");
            }

            var played = summary.RoundsPlayed[t];
            head.AppendLine($"| раундов со стройкой {summary.BuildRounds[t]}/{played}, построек/улучшений {summary.BuildActions[t]}" +
                            (summary.DefeatRound[t] > 0 ? $" | база разрушена на раунде {summary.DefeatRound[t]}" : ""));
        }

        return head + "\n" + sb;
    }

    private static BaseState Base(Frame fr, int team) {
        fr.TryFindBaseByTeam((Team)team, out var b);
        return b;
    }

    private static int TierSum(Frame fr, BaseState b) {
        var sum = 0;
        foreach (var pair in b.Buildings) {
            sum += pair.Value.Tier + 1 + (pair.Value.IsSpecialized ? 1 : 0);
        }

        return sum;
    }

    private static string Bank(BaseState b) {
        var parts = new List<string>();
        for (var r = 0; r < ResourceBank.Count; r++) {
            var amount = b.Bank[(ResourceType)r];
            if (amount != 0 || r == 0) parts.Add($"{(ResourceType)r}:{amount}");
        }

        return string.Join(" ", parts);
    }

    private static string Income(Frame fr, BaseState b) {
        var config = fr.FindConfig<BaseConfig>(b.ConfigId);
        var parts = new List<string> { $"F{config.incomePerPhase + BuildingUtility.IncomeBonus(fr, b, ResourceType.Food)}" };
        for (var r = 1; r < ResourceBank.Count; r++) {
            var income = BuildingUtility.IncomeBonus(fr, b, (ResourceType)r);
            if (income > 0) parts.Add($"{(ResourceType)r}{income}");
        }

        return string.Join(" ", parts);
    }

    private static int Army(Frame fr, Team team) {
        var value = 0;
        foreach (var unit in fr.Units.Values) {
            if (!unit.IsAlive || unit.IsSummoned || unit.Team != team) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config != null) value += EconomyUtility.Value(ResourceUtility.PriceOf(config));
        }

        return value;
    }

    /** Решения ИИ за закупку: "армия до цели x3, стройка x1 | итог: ждёт". */
    private static string Decision(Simulation sim, Team team) {
        var ai = sim.Systems.OfType<AISystem>().FirstOrDefault(a => a.ControlledTeam == team);
        if (ai == null) return "";
        var counts = ai.History.Where(h => h != "расставляет руку").GroupBy(h => h)
            .Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key);
        var text = string.Join(", ", counts) + " | итог: " + ai.Decision;
        ai.History.Clear();
        return text;
    }
}
