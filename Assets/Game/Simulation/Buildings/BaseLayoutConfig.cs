using System;
using System.Collections.Generic;
using UnityEngine;

/**
 * Раскладка зданий на базе: сетка клеток с отступами и список зданий.
 * Сетка стоит относительно центра базы (offset), для правой команды зеркалится.
 * Если в World ассет не назначен, используется раскладка по умолчанию (CreateDefault).
 */
[CreateAssetMenu(menuName = "Game/Config/Base Layout")]
public sealed class BaseLayoutConfig : ScriptableObject {
    [Min(1)] public int columns = 5;
    [Min(1)] public int rows = 2;
    [Tooltip("Размер квадратной клетки здания")]
    public float cellSize = 4f;
    [Tooltip("Отступ между клетками")]
    public float spacing = 1f;
    [Tooltip("Центр сетки относительно центра базы; +y — от поля наружу")]
    public Vector2 offset = new Vector2(0f, 10f);

    public BuildingConfig[] buildings = Array.Empty<BuildingConfig>();

    public float Pitch => cellSize + spacing;

    // ---------- Раскладка по умолчанию ----------

    public static BaseLayoutConfig CreateDefault() {
        var layout = CreateInstance<BaseLayoutConfig>();
        layout.name = "Default Base Layout";
        layout.buildings = CreateDefaultBuildings().ToArray();
        return layout;
    }

    public static List<BuildingConfig> CreateDefaultBuildings() {
        var list = new List<BuildingConfig>();

        var barracksColors = new[] {
            new Color(0.75f, 0.35f, 0.3f), new Color(0.35f, 0.6f, 0.35f),
            new Color(0.4f, 0.45f, 0.75f), new Color(0.7f, 0.6f, 0.3f),
        };
        var barracksNames = new[] { "Казарма I", "Казарма II", "Казарма III", "Казарма IV" };

        for (var i = 0; i < 4; i++) {
            var b = Create("Barracks " + (i + 1), barracksNames[i], BuildingKind.Units, new Vector2Int(i, 0), barracksColors[i]);
            b.description = "Нанимает юнитов своего типа текущей эпохи. Улучшения усиливают этих юнитов.";
            b.unitType = (EntityType)i;
            b.tiers = new[] {
                Tier(20, default),
                Tier(60, new BuildingBonus { unitHealth = 0.1f, unitDamage = 0.1f }),
                Tier(120, new BuildingBonus { unitHealth = 0.1f, unitDamage = 0.1f, unitAttackSpeed = 0.1f }),
            };
            if (i == 0) {
                b.specializations = new[] {
                    Spec("Ветераны", "Точные и опасные удары", 200,
                        new BuildingBonus { unitDamage = 0.1f, unitCritChance = 0.1f }),
                    Spec("Стражи", "Крепкие защитники", 200, new BuildingBonus { unitHealth = 0.3f }),
                };
            } else if (i == 1) {
                b.specializations = new[] {
                    Spec("Натиск", "Быстрые и яростные", 200,
                        new BuildingBonus { unitMoveSpeed = 0.2f, unitAttackSpeed = 0.1f }),
                    Spec("Закалка", "Живучие бойцы", 200,
                        new BuildingBonus { unitHealth = 0.25f, unitDamage = 0.1f }),
                };
            }

            list.Add(b);
        }

        var towers = Create("Towers", "Мастерская башен", BuildingKind.Towers, new Vector2Int(4, 0),
            new Color(0.5f, 0.5f, 0.55f));
        towers.description = "Открывает слоты, строит и сносит турели. Улучшения усиливают все турели.";
        towers.tiers = new[] {
            Tier(25, default),
            Tier(70, new BuildingBonus { turretDamage = 0.15f, turretAttackSpeed = 0.1f }),
            Tier(140, new BuildingBonus { turretDamage = 0.15f, turretRange = 0.1f }),
        };
        towers.specializations = new[] {
            Spec("Дальнобойные", "Башни бьют дальше", 220, new BuildingBonus { turretRange = 0.25f }),
            Spec("Тяжёлые снаряды", "Башни бьют больнее", 220, new BuildingBonus { turretDamage = 0.35f }),
        };
        list.Add(towers);

        var mine = Create("Gold Mine", "Золотой рудник", BuildingKind.Economy, new Vector2Int(0, 1),
            new Color(0.85f, 0.7f, 0.2f));
        mine.description = "Добывает золото: доход после каждого боя.";
        mine.resource = ResourceType.Gold;
        mine.tiers = new[] {
            Tier(30, new BuildingBonus { income = 5 }),
            Tier(80, new BuildingBonus { income = 10 }),
            Tier(160, new BuildingBonus { income = 15 }),
        };
        list.Add(mine);

        var architect = Create("Architect", "Архитектор", BuildingKind.Architect, new Vector2Int(1, 1),
            new Color(0.55f, 0.4f, 0.65f));
        architect.description = "Заказ бонусных и уникальных зданий. Улучшения открывают новые проекты.";
        architect.tiers = new[] { Tier(40, default), Tier(100, default), Tier(200, default) };
        list.Add(architect);

        var banner = Create("Banner", "Знамя", BuildingKind.Bonus, default, new Color(0.8f, 0.25f, 0.25f));
        banner.description = "Воодушевляет всех юнитов.";
        banner.bonusPosition = new Vector2(-16.5f, 7.5f);
        banner.requiredArchitectTier = 0;
        banner.tiers = new[] {
            Tier(60, new BuildingBonus { unitDamage = 0.05f }),
            Tier(120, new BuildingBonus { unitDamage = 0.05f }),
        };
        list.Add(banner);

        var temple = Create("Temple", "Храм", BuildingKind.Bonus, default, new Color(0.9f, 0.9f, 0.75f));
        temple.description = "Благословение: все юниты крепче.";
        temple.bonusPosition = new Vector2(16.5f, 7.5f);
        temple.requiredArchitectTier = 1;
        temple.tiers = new[] {
            Tier(120, new BuildingBonus { unitHealth = 0.1f }),
            Tier(200, new BuildingBonus { unitHealth = 0.1f }),
        };
        list.Add(temple);

        var treasury = Create("Treasury", "Сокровищница", BuildingKind.Bonus, default, new Color(0.95f, 0.8f, 0.3f));
        treasury.description = "Дополнительный доход после каждого боя.";
        treasury.bonusPosition = new Vector2(-16.5f, 12.5f);
        treasury.requiredArchitectTier = 2;
        treasury.tiers = new[] { Tier(150, new BuildingBonus { income = 25 }) };
        list.Add(treasury);

        return list;
    }

    private static BuildingConfig Create(string assetName, string displayName, BuildingKind kind, Vector2Int cell,
        Color color) {
        var config = CreateInstance<BuildingConfig>();
        config.name = assetName;
        config.displayName = displayName;
        config.kind = kind;
        config.cell = cell;
        config.color = color;
        return config;
    }

    private static BuildingTier Tier(int cost, BuildingBonus bonus) {
        return new BuildingTier { cost = cost, bonus = bonus };
    }

    private static BuildingSpecialization Spec(string specName, string description, int cost, BuildingBonus bonus) {
        return new BuildingSpecialization { name = specName, description = description, cost = cost, bonus = bonus };
    }
}
