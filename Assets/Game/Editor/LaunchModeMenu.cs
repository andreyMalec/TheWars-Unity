using UnityEditor;

/**
 * Варианты запуска в редакторе:
 *   TheWars/Launch/Play Debug       — тестовые юниты, дебаг-меню F1, тестовые сценарии;
 *   TheWars/Launch/Play Production  — только игровой контент.
 * Пункты Mode/... только переключают вариант для обычной кнопки Play (галочка — текущий).
 */
public static class LaunchModeMenu {
    private const string Root = "TheWars/Launch/";
    private const string ModeDebug = Root + "Mode: Debug";
    private const string ModeProduction = Root + "Mode: Production";

    public static LaunchMode Current {
        get => (LaunchMode)EditorPrefs.GetInt(LaunchSettings.EditorPrefsKey, (int)LaunchMode.Debug);
        set => EditorPrefs.SetInt(LaunchSettings.EditorPrefsKey, (int)value);
    }

    [MenuItem(Root + "Play Debug %#F5", priority = 0)]
    public static void PlayDebug() => Play(LaunchMode.Debug);

    [MenuItem(Root + "Play Production %#F6", priority = 1)]
    public static void PlayProduction() => Play(LaunchMode.Production);

    [MenuItem(ModeDebug, priority = 20)]
    public static void SetDebug() => Current = LaunchMode.Debug;

    [MenuItem(ModeProduction, priority = 21)]
    public static void SetProduction() => Current = LaunchMode.Production;

    [MenuItem(ModeDebug, true)]
    private static bool ValidateDebug() {
        Menu.SetChecked(ModeDebug, Current == LaunchMode.Debug);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(ModeProduction, true)]
    private static bool ValidateProduction() {
        Menu.SetChecked(ModeProduction, Current == LaunchMode.Production);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(Root + "Play Debug %#F5", true)]
    [MenuItem(Root + "Play Production %#F6", true)]
    private static bool ValidatePlay() => !EditorApplication.isPlayingOrWillChangePlaymode;

    public static void Play(LaunchMode mode) {
        Current = mode;
        EditorApplication.isPlaying = true;
    }
}
