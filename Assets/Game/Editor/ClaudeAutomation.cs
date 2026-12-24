using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/**
 * Хук автоматизации для внешних инструментов: опрашивает файл Temp/ClaudeAutomation/request.txt
 * и выполняет команду, результат пишет в Temp/ClaudeAutomation/result.txt.
 * Команды: generate | roster | bases | layout | tests [фильтр имени] | play <сценарий> | play-production | stop | refresh
 */
[InitializeOnLoad]
public static class ClaudeAutomation {
    public const string Dir = "Temp/ClaudeAutomation";
    private const string PendingScenarioKey = "ClaudeAutomation.PendingScenario";
    private static double _nextPoll;

    static ClaudeAutomation() {
        EditorApplication.update += Poll;
    }

    private static void Poll() {
        if (EditorApplication.timeSinceStartup < _nextPoll) return;
        _nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        var request = Path.Combine(Dir, "request.txt");
        if (!File.Exists(request)) return;

        var text = File.ReadAllText(request).Trim();
        File.Delete(request);
        var space = text.IndexOf(' ');
        var command = space < 0 ? text : text.Substring(0, space);
        var argument = space < 0 ? "" : text.Substring(space + 1).Trim();

        try {
            switch (command) {
                case "generate":
                    Write("result.txt", "generate OK: " + AbilityAssetGenerator.Generate());
                    break;
                case "roster":
                    Write("result.txt", "roster OK: " + RosterGenerator.Generate());
                    break;
                case "bases":
                    Write("result.txt", "bases OK: " + BaseBalanceGenerator.Generate());
                    break;
                case "slow-attacks":
                    Write("result.txt", "slow-attacks OK: " + SlowAttackAnimations.CreateAll());
                    break;
                case "counters-trace":
                    var names = argument.Split('|');
                    Write("trace.txt", CounterMatrixGenerator.Trace(names[0].Trim(), names.Length > 1 ? names[1].Trim() : ""));
                    Write("result.txt", "counters-trace OK");
                    break;
                case "counters":
                    Write("result.txt", "counters OK: " + CounterMatrixGenerator.Build());
                    break;
                case "layout-add":
                    Write("result.txt", "layout-add OK: " + BaseLayoutAssetGenerator.AddMissing());
                    break;
                case "layout":
                    Write("result.txt", "layout OK: " + BaseLayoutAssetGenerator.Generate());
                    break;
                case "tests":
                    RunTests(argument);
                    break;
                case "play":
                    // Сценарии и тестовые юниты есть только в варианте Debug
                    SessionState.SetString(PendingScenarioKey, argument);
                    LaunchModeMenu.Play(LaunchMode.Debug);
                    Write("result.txt", $"play requested: {argument}");
                    break;
                case "play-production":
                    LaunchModeMenu.Play(LaunchMode.Production);
                    Write("result.txt", "play-production requested");
                    break;
                case "stop":
                    EditorApplication.isPlaying = false;
                    Write("result.txt", "stop OK");
                    break;
                case "aivsai":
                    var args = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var rounds = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 60;
                    var matches = args.Length > 1 && int.TryParse(args[1], out var parsedMatches) ? parsedMatches : 1;
                    Write("aivsai.txt", matches > 1 ? AiVsAiSimulator.RunMatches(rounds, matches) : AiVsAiSimulator.Run(rounds));
                    Write("result.txt", "aivsai OK");
                    break;
                case "refresh":
                    AssetDatabase.Refresh();
                    Write("result.txt", "refresh OK");
                    break;
                default:
                    Write("result.txt", $"unknown command: {text}");
                    break;
            }
        } catch (Exception e) {
            Write("result.txt", $"{command} FAILED: {e}");
        }
    }

    /** Сценарий, запрошенный командой play: забирается рантаймом после старта игры. */
    public static string TakePendingScenario() {
        var value = SessionState.GetString(PendingScenarioKey, "");
        SessionState.EraseString(PendingScenarioKey);
        return value;
    }

    public static void Write(string file, string content) {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Path.Combine(Dir, file), content);
    }

    private static void RunTests(string filter) {
        Write("result.txt", "tests RUNNING");
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(new Callbacks());

        var testFilter = new Filter {
            testMode = TestMode.EditMode,
            assemblyNames = new[] { "TheWars.Tests" },
        };
        if (!string.IsNullOrEmpty(filter)) testFilter.groupNames = new[] { filter };

        api.Execute(new ExecutionSettings(testFilter));
    }

    private sealed class Callbacks : ICallbacks {
        public void RunStarted(ITestAdaptor testsToRun) {
        }

        public void RunFinished(ITestResultAdaptor result) {
            var sb = new StringBuilder();
            sb.AppendLine($"tests DONE: passed {result.PassCount}, failed {result.FailCount}, skipped {result.SkipCount}");
            Append(sb, result);
            Write("result.txt", sb.ToString());
        }

        public void TestStarted(ITestAdaptor test) {
        }

        public void TestFinished(ITestResultAdaptor result) {
        }

        private static void Append(StringBuilder sb, ITestResultAdaptor result) {
            if (!result.HasChildren) {
                sb.AppendLine($"[{result.TestStatus}] {result.Test.FullName}");
                if (result.TestStatus == TestStatus.Failed) {
                    sb.AppendLine("    " + result.Message?.Replace("\n", "\n    "));
                }

                return;
            }

            foreach (var child in result.Children) Append(sb, child);
        }
    }
}
