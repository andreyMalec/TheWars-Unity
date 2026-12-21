using System;
using UnityEngine;

/** Вариант запуска игры. */
public enum LaunchMode {
    // Только игровой контент: без тестовых юнитов и дебаг-меню
    Production,
    // Тестовые юниты (конфиги без эпохи), дебаг-меню F1, тестовые сценарии
    Debug,
}

/**
 * Выбор варианта запуска:
 *   - в редакторе — меню TheWars/Launch (запоминается в EditorPrefs, по умолчанию Debug);
 *   - в сборке — аргумент командной строки "-launchMode debug|production",
 *     иначе Debug для Development Build и Production для релизной сборки.
 */
public static class LaunchSettings {
    public const string EditorPrefsKey = "TheWars.LaunchMode";
    public const string CommandLineArg = "-launchMode";

    public static LaunchMode Resolve() {
        if (TryFromCommandLine(out var mode)) return mode;
#if UNITY_EDITOR
        return (LaunchMode)UnityEditor.EditorPrefs.GetInt(EditorPrefsKey, (int)LaunchMode.Debug);
#else
        return UnityEngine.Debug.isDebugBuild ? LaunchMode.Debug : LaunchMode.Production;
#endif
    }

    private static bool TryFromCommandLine(out LaunchMode mode) {
        mode = LaunchMode.Production;
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++) {
            if (!string.Equals(args[i], CommandLineArg, StringComparison.OrdinalIgnoreCase)) continue;
            return Enum.TryParse(args[i + 1], true, out mode);
        }

        return false;
    }
}
