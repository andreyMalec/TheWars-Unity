using System.IO;
using UnityEditor;
using UnityEngine;

/**
 * Выгружает раскладку зданий по умолчанию (BaseLayoutConfig.CreateDefault) в ассеты
 * Assets/Game/Configs/Buildings и назначает её в World базы конфигов — дальше её можно править в инспекторе.
 */
public static class BaseLayoutAssetGenerator {
    private const string Folder = "Assets/Game/Configs/Buildings";
    private const string DatabasePath = "Assets/Config Database.asset";

    [MenuItem("TheWars/Create Base Layout Assets")]
    public static void Generate() {
        Directory.CreateDirectory(Folder);

        var layoutPath = $"{Folder}/Base Layout.asset";
        if (AssetDatabase.LoadAssetAtPath<BaseLayoutConfig>(layoutPath) != null &&
            !EditorUtility.DisplayDialog("Base Layout", "Раскладка уже существует. Перезаписать здания?",
                "Перезаписать", "Отмена")) {
            return;
        }

        var layout = BaseLayoutConfig.CreateDefault();
        var buildings = layout.buildings;
        for (var i = 0; i < buildings.Length; i++) {
            var path = $"{Folder}/B {buildings[i].name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(buildings[i], path);
        }

        AssetDatabase.DeleteAsset(layoutPath);
        AssetDatabase.CreateAsset(layout, layoutPath);

        var database = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        if (database != null) {
            var serialized = new SerializedObject(database);
            serialized.FindProperty("world.baseLayout").objectReferenceValue = layout;
            serialized.ApplyModifiedProperties();
        }

        AssetDatabase.SaveAssets();
        Selection.activeObject = layout;
        Debug.Log($"[BaseLayout] Создано зданий: {buildings.Length}, раскладка: {layoutPath}");
    }
}
