using UnityEditor;
using UnityEngine;

/**
 * Свои тайминги атак для юнитов на общем префабе: создаёт вариант префаба юнита (Presentation/Roster/E*),
 * задаёт в нём UnitAnimator.attackTimings, пересоздаёт клипы (AttackClipRetimer) и печёт attackTicks в конфиг.
 * Обычный путь — задать attackTimings в инспекторе префаба и нажать BakeConfigs на UnitConfigBaker;
 * этот инструмент нужен, чтобы отделить юнита от общего префаба одним действием.
 */
public static class SlowAttackAnimations {
    private const string UnitsFolder = "Assets/Game/Configs/Roster/Units";
    private const string RosterFolder = "Assets/Presentation/Roster";

    // Юнит -> восстановление после удара, сек (удар — как в исходном клипе)
    private static readonly (string unit, float recovery)[] Units = {
        ("E3 Crossbowman", 1.0f),
        ("E4 Musketeer", 0.4f),
    };

    [MenuItem("TheWars/Apply Unit Attack Timings")]
    public static void ApplyFromMenu() {
        Debug.Log("[AttackTimings] " + CreateAll());
    }

    public static string CreateAll() {
        var report = new System.Text.StringBuilder();
        foreach (var (unitName, recovery) in Units) {
            var timing = new AttackTiming { recovery = recovery };
            report.AppendLine(Apply(unitName, new UnitAttackTimings {
                standingMelee = timing, standingRanged = timing, walkingRanged = timing,
            }));
        }

        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    public static string Apply(string unitName, UnitAttackTimings timings) {
        var config = AssetDatabase.LoadAssetAtPath<UnitConfig>($"{UnitsFolder}/{unitName}.asset");
        if (config == null || config.prefab == null) return $"{unitName}: нет конфига или префаба";

        var variantPath = $"{RosterFolder}/{unitName.Split(' ')[0]}/{unitName}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(variantPath) == null) {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(variantPath)!);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(config.prefab);
            PrefabUtility.SaveAsPrefabAsset(instance, variantPath);
            Object.DestroyImmediate(instance);
        }

        var contents = PrefabUtility.LoadPrefabContents(variantPath);
        UnitAnimationConfig clips;
        try {
            var animator = contents.GetComponent<UnitAnimator>();
            animator.attackTimings = timings;
            var baker = contents.GetComponent<UnitConfigBaker>();
            if (baker != null) {
                var serialized = new SerializedObject(baker);
                serialized.FindProperty("unitConfig").objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            // Клипы кладём рядом с вариантом: путь берём из него, а не из временной сцены
            var folder = $"{System.IO.Path.GetDirectoryName(variantPath)!.Replace('\\', '/')}/Animations";
            System.IO.Directory.CreateDirectory(folder);
            var config2 = animator.animationConfig;
            config2.StandingMeleeAttack = AttackClipRetimer.Retime(config2.StandingMeleeAttack, timings.standingMelee, $"{folder}/{unitName} StandingMeleeAttack.anim");
            config2.StandingRangedAttack = AttackClipRetimer.Retime(config2.StandingRangedAttack, timings.standingRanged, $"{folder}/{unitName} StandingRangedAttack.anim");
            config2.WalkingRangedAttack = AttackClipRetimer.Retime(config2.WalkingRangedAttack, timings.walkingRanged, $"{folder}/{unitName} WalkingRangedAttack.anim");
            animator.animationConfig = config2;
            clips = config2;
            PrefabUtility.SaveAsPrefabAsset(contents, variantPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        Undo.RecordObject(config, "Apply Attack Timings");
        config.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variantPath);
        config.attackTicks.standingMelee = clips.StandingMeleeAttack.AttackTicks();
        config.attackTicks.standingRanged = clips.StandingRangedAttack.AttackTicks();
        config.attackTicks.walkingRanged = clips.WalkingRangedAttack.AttackTicks();
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssetIfDirty(config);

        var ticks = config.attackTicks.standingRanged;
        return $"{unitName}: {variantPath}, атака " + (ticks == null ? "-" : string.Join(", ", System.Array.ConvertAll(ticks, t => $"{t.type} {t.value}")));
    }
}
