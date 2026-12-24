#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/**
 * Создаёт клипы атак по временным меткам (UnitAnimator.attackTimings): копия клипа, у которой участок
 * до удара (событие Execute) растянут до execute секунд, а участок после — до recovery секунд.
 * Ключи кривых (в т.ч. спрайтовые) и события двигаются по времени, значения не меняются.
 * Метки абсолютные, поэтому повторный запуск на уже перетаймленном клипе даёт тот же результат.
 */
public static class AttackClipRetimer {
    /** Перетаймливает клипы атак юнита и подставляет их в animationConfig. Возвращает, изменилось ли что-то. */
    public static bool Apply(UnitAnimator animator) {
        var timings = animator.attackTimings;
        if (!timings.standingMelee.IsSet && !timings.standingRanged.IsSet && !timings.walkingRanged.IsSet) return false;

        var folder = Folder(animator.gameObject);
        if (folder == null) {
            Debug.LogWarning("[AttackClipRetimer] Префаб не найден: откройте префаб или его экземпляр");
            return false;
        }

        Directory.CreateDirectory(folder);
        var prefix = PrefabName(animator.gameObject);
        Undo.RecordObject(animator, "Retime Attack Clips");
        var config = animator.animationConfig;
        config.StandingMeleeAttack = Retime(config.StandingMeleeAttack, timings.standingMelee, $"{folder}/{prefix} StandingMeleeAttack.anim");
        config.StandingRangedAttack = Retime(config.StandingRangedAttack, timings.standingRanged, $"{folder}/{prefix} StandingRangedAttack.anim");
        config.WalkingRangedAttack = Retime(config.WalkingRangedAttack, timings.walkingRanged, $"{folder}/{prefix} WalkingRangedAttack.anim");
        animator.animationConfig = config;
        EditorUtility.SetDirty(animator);
        AssetDatabase.SaveAssets();
        return true;
    }

    /** Клип с ударом через execute и восстановлением recovery (0 — как в source). */
    public static AnimationClip Retime(AnimationClip source, AttackTiming timing, string path) {
        if (source == null || !timing.IsSet) return source;

        var events = AnimationUtility.GetAnimationEvents(source);
        var hit = -1f;
        foreach (var e in events) {
            if (e.functionName == "Execute") hit = Mathf.Max(hit, e.time);
        }

        var length = source.length;
        if (hit < 0f) {
            Debug.LogWarning($"[AttackClipRetimer] В клипе {source.name} нет события Execute — тайминг не применён");
            return source;
        }

        var newHit = timing.execute > 0f ? timing.execute : hit;
        var recovery = length - hit;
        var newRecovery = timing.recovery > 0f ? timing.recovery : recovery;
        var before = hit > 0.0001f ? newHit / hit : 1f;
        var after = recovery > 0.0001f ? newRecovery / recovery : 1f;
        float Remap(float time) => time <= hit ? time * before : newHit + (time - hit) * after;
        float Stretch(float time) => time <= hit ? before : after;

        // Исходник и результат — один и тот же клип (повторный bake): сначала читаем всё из исходника
        var curves = AnimationUtility.GetCurveBindings(source);
        var curveData = new AnimationCurve[curves.Length];
        for (var i = 0; i < curves.Length; i++) curveData[i] = AnimationUtility.GetEditorCurve(source, curves[i]);
        var references = AnimationUtility.GetObjectReferenceCurveBindings(source);
        var referenceData = new ObjectReferenceKeyframe[references.Length][];
        for (var i = 0; i < references.Length; i++) referenceData[i] = AnimationUtility.GetObjectReferenceCurve(source, references[i]);
        var settings = AnimationUtility.GetAnimationClipSettings(source);

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
        }

        if (clip != source) EditorUtility.CopySerialized(source, clip);
        clip.name = Path.GetFileNameWithoutExtension(path);
        clip.ClearCurves();

        for (var i = 0; i < curves.Length; i++) {
            var keys = curveData[i].keys;
            for (var k = 0; k < keys.Length; k++) {
                // Касательные — производные по времени: делим на коэффициент растяжения участка
                var stretch = Stretch(keys[k].time);
                if (stretch > 0.0001f) {
                    keys[k].inTangent /= stretch;
                    keys[k].outTangent /= stretch;
                }

                keys[k].time = Remap(keys[k].time);
            }

            AnimationUtility.SetEditorCurve(clip, curves[i], new AnimationCurve(keys));
        }

        for (var i = 0; i < references.Length; i++) {
            var keys = referenceData[i];
            for (var k = 0; k < keys.Length; k++) keys[k].time = Remap(keys[k].time);
            AnimationUtility.SetObjectReferenceCurve(clip, references[i], keys);
        }

        for (var i = 0; i < events.Length; i++) events[i].time = Remap(events[i].time);
        AnimationUtility.SetAnimationEvents(clip, events);

        settings.startTime = 0f;
        settings.stopTime = newHit + newRecovery;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static string PrefabPath(GameObject gameObject) {
        var stage = PrefabStageUtility.GetPrefabStage(gameObject);
        if (stage != null) return stage.assetPath;
        var path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);
        if (!string.IsNullOrEmpty(path)) return path;
        path = AssetDatabase.GetAssetPath(gameObject);
        return string.IsNullOrEmpty(path) ? null : path;
    }

    private static string Folder(GameObject gameObject) {
        var path = PrefabPath(gameObject);
        return path == null ? null : $"{Path.GetDirectoryName(path)!.Replace('\\', '/')}/Animations";
    }

    private static string PrefabName(GameObject gameObject) {
        var path = PrefabPath(gameObject);
        return path == null ? gameObject.name : Path.GetFileNameWithoutExtension(path);
    }
}
#endif
