using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/**
 * Выгружает раскладку зданий по умолчанию (BaseLayoutConfig.CreateDefault) в ассеты
 * Assets/Game/Configs/Buildings и назначает её в World базы конфигов — дальше её можно править в инспекторе.
 * Существующие ассеты обновляются на месте (GUID и ссылки сохраняются), лишние "B *.asset" удаляются.
 */
public static class BaseLayoutAssetGenerator {
    private const string Folder = "Assets/Game/Configs/Buildings";
    private const string DatabasePath = "Assets/Config Database.asset";

    [MenuItem("TheWars/Create Base Layout Assets")]
    public static void GenerateFromMenu() {
        if (File.Exists($"{Folder}/Base Layout.asset") &&
            !EditorUtility.DisplayDialog("Base Layout", "Раскладка уже существует. Перезаписать здания значениями по умолчанию?",
                "Перезаписать", "Отмена")) {
            return;
        }

        Generate();
    }

    public static string Generate() {
        Directory.CreateDirectory(Folder);
        var database = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        var epochs = database != null ? (IReadOnlyList<Epoch>)database.Epoches.ToList() : new List<Epoch>();

        var defaults = BaseLayoutConfig.CreateDefault(epochs);
        var saved = new List<BuildingConfig>();
        var keep = new HashSet<string>();
        foreach (var building in defaults.buildings) {
            var path = $"{Folder}/B {building.name}.asset";
            keep.Add(path);
            saved.Add(SaveOrUpdate(building, path));
        }

        foreach (var guid in AssetDatabase.FindAssets("t:BuildingConfig", new[] { Folder })) {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!keep.Contains(path)) AssetDatabase.DeleteAsset(path);
        }

        defaults.buildings = saved.ToArray();
        var layout = SaveOrUpdate(defaults, $"{Folder}/Base Layout.asset");

        if (database != null) {
            var serialized = new SerializedObject(database);
            serialized.FindProperty("world.baseLayout").objectReferenceValue = layout;
            serialized.ApplyModifiedProperties();
        }

        AssetDatabase.SaveAssets();
        var message = $"зданий: {saved.Count}";
        Debug.Log($"[BaseLayout] Создано/обновлено {message}");
        return message;
    }

    /**
     * Добавляет в раскладку только новые здания из CreateDefault (их ассетов ещё нет), не трогая существующие:
     * ручные правки цен и бонусов сохраняются.
     */
    [MenuItem("TheWars/Add New Default Buildings")]
    public static string AddMissing() {
        var database = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        var epochs = database != null ? (IReadOnlyList<Epoch>)database.Epoches.ToList() : new List<Epoch>();
        var layout = AssetDatabase.LoadAssetAtPath<BaseLayoutConfig>($"{Folder}/Base Layout.asset");
        if (layout == null) return Generate();

        var added = new List<string>();
        var buildings = layout.buildings.ToList();
        foreach (var building in BaseLayoutConfig.CreateDefaultBuildings(epochs)) {
            var path = $"{Folder}/B {building.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<BuildingConfig>(path);
            if (existing == null) {
                AssetDatabase.CreateAsset(building, path);
                existing = building;
                added.Add(building.name);
            }

            if (!buildings.Contains(existing)) buildings.Add(existing);
        }

        Undo.RecordObject(layout, "Add Buildings");
        layout.buildings = buildings.ToArray();
        EditorUtility.SetDirty(layout);
        AssetDatabase.SaveAssets();
        var message = added.Count > 0 ? "добавлены: " + string.Join(", ", added) : "новых зданий нет";
        Debug.Log($"[BaseLayout] {message}");
        return message;
    }

    private static T SaveOrUpdate<T>(T created, string path) where T : ScriptableObject {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null) {
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        var assetName = existing.name;
        EditorUtility.CopySerialized(created, existing);
        existing.name = assetName;
        EditorUtility.SetDirty(existing);
        return existing;
    }
}
