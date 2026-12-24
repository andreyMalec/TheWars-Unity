using UnityEditor;
using UnityEngine;

/**
 * Общие правила сохранения для *ConfigBaker: Unity записывает ассет на диск, только если он помечен
 * изменённым. Прямое присваивание полей этого не делает, поэтому запеченные значения иногда терялись.
 */
public static class BakerUtility {
    /** Перед изменениями: запоминаем объекты для Undo (заодно Unity узнаёт об изменениях). */
    public static void Begin(string action, params Object[] targets) {
        foreach (var target in targets) {
            if (target != null) Undo.RecordObject(target, action);
        }
    }

    /**
     * После изменений: конфиг сразу пишется на диск, правки компонентов префаба (выключенные коллайдеры
     * и т.п.) фиксируются как изменения экземпляра/префаба — их сохранит обычное сохранение сцены/префаба.
     */
    public static void Save(ScriptableObject config, params Object[] prefabObjects) {
        if (config != null) {
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
        }

        foreach (var target in prefabObjects) {
            if (target == null) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(target)) {
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            } else {
                EditorUtility.SetDirty(target);
            }
        }

        if (config != null) Debug.Log($"[Baker] {config.name} сохранён");
    }

    /**
     * Для OnValidate: ссылка конфига на префаб бейкера. Помечает ассет изменённым, только если ссылка
     * поменялась (SaveAssets внутри OnValidate вызывать нельзя — запишется при сохранении проекта).
     */
    public static bool BakePrefabReference(ScriptableObject config, GameObject owner, ref GameObject prefabField) {
        var path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(owner);
        if (string.IsNullOrEmpty(path)) return false;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefabField == prefab) return false;
        prefabField = prefab;
        EditorUtility.SetDirty(config);
        Debug.Log($"[Baker] {config.name}: prefab = {path}");
        return true;
    }
}
