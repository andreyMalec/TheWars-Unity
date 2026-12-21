using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using UnityEngine;

[Serializable]
public struct ConfigEntry {
    public string type;
    public ScriptableObject[] items;
}

[CreateAssetMenu(menuName = "Game/Config Database")]
public sealed class ConfigDatabase : ScriptableObject {
    [SerializeField] private bool validate;
    [SerializeField] private World world;
    [SerializeField] private Epoch[] epoches = Array.Empty<Epoch>();
    [SerializeField] private ConfigEntry[] configs = Array.Empty<ConfigEntry>();

    private readonly Dictionary<Type, Dictionary<ConfigId, EntityConfig>> _byId = new();
    private readonly Dictionary<Type, Dictionary<Epoch, Dictionary<EntityType, EntityConfig>>> _byEpochAndType = new();

    public ImmutableArray<Epoch> Epoches => epoches.ToImmutableArray();
    // Подключены ли тестовые конфиги (юниты без эпохи); false в варианте запуска Production
    public bool IncludesDebugConfigs { get; private set; } = true;
    public World World => world;

    private void OnEnable() {
        RebuildCache();
    }

    /** Тестовый конфиг: юнит без эпохи (сгенерированные "U ..." для сценариев и дебаг-меню). */
    public static bool IsDebugConfig(ScriptableObject item) {
        return item is UnitConfig unit && unit.epoch == null && !unit.summonOnly;
    }

    public void RebuildCache() {
        RebuildCache(true);
    }

    /** includeDebug = false — тестовые конфиги не регистрируются (вариант запуска Production). */
    public void RebuildCache(bool includeDebug) {
        IncludesDebugConfigs = includeDebug;
        _byId.Clear();
        _byEpochAndType.Clear();

        for (var i = 0; i < configs.Length; i++) {
            var config = configs[i];
            if (config.items.Length == 0) continue;
            var type = FirstType(config.items);
            if (type == null) continue;
            _byId[type] = new Dictionary<ConfigId, EntityConfig>();
            _byEpochAndType[type] = new Dictionary<Epoch, Dictionary<EntityType, EntityConfig>>();

            for (var j = 0; j < config.items.Length; j++) {
                // Пропавшие ссылки (удалённые ассеты) не ломают кэш
                if (config.items[j] == null) continue;
                if (!includeDebug && IsDebugConfig(config.items[j])) continue;
                var item = (EntityConfig)config.items[j];
                _byId[type][item.id] = item;
                // Конфиги без эпохи (тестовые юниты) доступны только по id, в магазин не попадают
                // Призываемые юниты в магазин не попадают
                if (config.items[j] is UnitConfig { summonOnly: true }) continue;
                if (config.items[j] is TypedEntity typed && typed._epoch != null) {
                    if (!_byEpochAndType[type].ContainsKey(typed._epoch)) {
                        _byEpochAndType[type][typed._epoch] = new Dictionary<EntityType, EntityConfig>();
                    }

                    _byEpochAndType[type][typed._epoch][typed._entityType] = item;
                }
            }
        }
    }

    private static Type FirstType(ScriptableObject[] items) {
        for (var i = 0; i < items.Length; i++) {
            if (items[i] != null) return items[i].GetType();
        }

        return null;
    }

    private void OnValidate() {
        for (var i = 0; i < configs.Length; i++) {
            var config = configs[i];
            if (config.items.Length == 0) continue;
            var type = config.items[0]?.GetType();
            if (type == null) continue;
            configs[i].type = type.Name;

            for (var j = 0; j < config.items.Length; j++) {
                var item = config.items[j];
                if (item is EntityConfig) {
                    if (item.GetType() != type) {
                        Debug.LogError(
                            $"[ConfigDatabase] Config item {item.name} is of type {item.GetType()} but expected {type}");
                    }
                } else {
                    Debug.LogError($"[ConfigDatabase] Config item {item.name} is not of type EntityConfig");
                }
            }
        }

        Debug.Log($"[ConfigDatabase] Invalidated");
    }

    /** Регистрирует созданный в рантайме конфиг по id (тесты, дебаг); пропадает при RebuildCache. */
    public void RegisterRuntime<T>(T config) where T : ScriptableObject, EntityConfig {
        var type = typeof(T);
        if (!_byId.TryGetValue(type, out var map)) {
            map = new Dictionary<ConfigId, EntityConfig>();
            _byId[type] = map;
        }

        map[config.id] = config;
    }

    /** Все конфиги типа (для дебаг-меню и тестовых сценариев). */
    public IEnumerable<T> All<T>() where T : EntityConfig {
        if (!_byId.TryGetValue(typeof(T), out var map)) yield break;
        foreach (var pair in map) {
            if (pair.Value is T config) yield return config;
        }
    }

    public T FindByName<T>(string assetName) where T : ScriptableObject, EntityConfig {
        foreach (var config in All<T>()) {
            if (config != null && config.name == assetName) return config;
        }

        return null;
    }

    public T GetConfig<T>(ConfigId configId) where T : EntityConfig {
        if (_byId.TryGetValue(typeof(T), out var map)) {
            if (map.TryGetValue(configId, out var config)) {
                if (config is T configInternal)
                    return configInternal;
            }
        }

        // Debug.Log($"[GetConfig] No config {typeof(T)} found for {configId}");
        return default(T);
    }

    public T GetConfig<T>(Epoch epoch, EntityType type) where T : EntityConfig {
        if (_byEpochAndType.TryGetValue(typeof(T), out var epoches)) {
            if (epoches.TryGetValue(epoch, out var map)) {
                if (map.TryGetValue(type, out var config)) {
                    if (config is T configInternal)
                        return configInternal;
                }
            }
        }

        // Debug.Log($"[GetConfig] No config {typeof(T)} found for epoch {epoch}, type {type}");
        return default(T);
    }
}