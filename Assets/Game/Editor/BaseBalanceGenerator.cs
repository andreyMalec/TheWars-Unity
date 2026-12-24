using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/**
 * Баланс баз по эпохам: здоровье, стартовые ресурсы, доход, порог перехода в следующую эпоху.
 * Конфиги баз недостающих эпох создаются копией последнего существующего (префаб и коллайдер оттуда же)
 * и регистрируются в Config Database.
 *
 * Логика чисел:
 *   - здоровье растёт вместе с уроном юнитов (x1, x1.6, x2.5, x4): бой заканчивается при потере 10% здоровья,
 *     и это должно быть несколько ударов, а не один;
 *   - healthPerUpgrade = разница стартового здоровья эпох: целая база остаётся целой;
 *   - доход — на 3-4 новых юнита за бой (цены юнитов в еде 10-30);
 *   - upgradeCost — прогресс эпохи нарастающим итогом (доход еды + цена убитых врагов):
 *     ~15 раундов на эпоху, подобрано симуляцией ИИ против ИИ (TheWars/Simulate AI vs AI).
 */
public static class BaseBalanceGenerator {
    private const string DatabasePath = "Assets/Config Database.asset";
    private const string Folder = "Assets";

    private readonly struct Balance {
        public readonly int Health;
        public readonly int StartResources;
        public readonly int Income;
        public readonly int UpgradeCost;

        public Balance(int health, int startResources, int income, int upgradeCost) {
            Health = health;
            StartResources = startResources;
            Income = income;
            UpgradeCost = upgradeCost;
        }
    }

    // Каменный век, Античность, Средневековье, Эпоха пороха
    private static readonly Balance[] Epochs = {
        new(500, 80, 40, 3600),
        new(800, 0, 60, 9600),
        new(1250, 0, 80, 14500),
        new(2000, 0, 100, 21000),
    };

    // Стоимость слотов турелей (слот 1 открыт сразу)
    private static readonly int[] SlotCosts = { 0, 20, 40, 80 };

    [MenuItem("TheWars/Apply Base Balance")]
    public static void GenerateFromMenu() {
        Debug.Log("[BaseBalance] " + Generate());
    }

    public static string Generate() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        if (db == null) throw new Exception("Нет Config Database");
        db.RebuildCache();
        var epochs = db.Epoches;

        var configs = new List<BaseConfig>();
        BaseConfig previous = null;
        for (var i = 0; i < Epochs.Length && i < epochs.Length; i++) {
            var config = db.GetConfig<BaseConfig>(epochs[i], EntityType.Type1);
            if (config == null) {
                if (previous == null) throw new Exception($"Нет конфига базы для первой эпохи {epochs[i].name}");
                var path = $"{Folder}/Base{i + 1} Config.asset";
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(previous), path)) {
                    throw new Exception($"Не удалось создать {path}");
                }

                config = AssetDatabase.LoadAssetAtPath<BaseConfig>(path);
                config.epoch = epochs[i];
                config.entityType = EntityType.Type1;
            }

            configs.Add(config);
            previous = config;
        }

        for (var i = 0; i < configs.Count; i++) {
            var config = configs[i];
            var balance = Epochs[i];
            var serialized = new SerializedObject(config);
            serialized.FindProperty("startHealth").intValue = balance.Health;
            serialized.FindProperty("startResources").intValue = balance.StartResources;
            serialized.FindProperty("incomePerPhase").intValue = balance.Income;
            serialized.FindProperty("upgradeCost").intValue = balance.UpgradeCost;
            // При переходе в следующую эпоху база получает разницу здоровья: целая остаётся целой
            serialized.FindProperty("healthPerUpgrade").intValue =
                i + 1 < Epochs.Length ? Epochs[i + 1].Health - balance.Health : 0;

            var slots = serialized.FindProperty("slotCost");
            if (slots != null && slots.isArray) {
                for (var s = 0; s < slots.arraySize && s < SlotCosts.Length; s++) {
                    var value = slots.GetArrayElementAtIndex(s).FindPropertyRelative("value");
                    if (value != null) value.intValue = SlotCosts[s];
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
        }

        Register(db, configs);
        AssetDatabase.SaveAssets();
        db.RebuildCache();
        return $"баз: {configs.Count}";
    }

    private static void Register(ConfigDatabase db, List<BaseConfig> bases) {
        var so = new SerializedObject(db);
        var configs = so.FindProperty("configs");
        SerializedProperty list = null;
        for (var i = 0; i < configs.arraySize; i++) {
            var entry = configs.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("type").stringValue == "BaseConfig") {
                list = entry.FindPropertyRelative("items");
                break;
            }
        }

        if (list == null) throw new Exception("В Config Database нет списка BaseConfig");
        foreach (var config in bases) {
            var exists = false;
            for (var i = 0; i < list.arraySize; i++) {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == config) exists = true;
            }

            if (exists) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = config;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(db);
    }
}
