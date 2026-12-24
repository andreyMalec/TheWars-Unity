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
    [Min(1)] public int columns = 6;
    [Min(1)] public int rows = 3;
    [Tooltip("Размер квадратной клетки здания")]
    public float cellSize = 4f;
    [Tooltip("Отступ между клетками")]
    public float spacing = 1f;
    [Tooltip("Центр сетки относительно центра базы; +y — от поля наружу")]
    public Vector2 offset = new Vector2(0f, 10f);

    public BuildingConfig[] buildings = Array.Empty<BuildingConfig>();

    public float Pitch => cellSize + spacing;

    // ---------- Раскладка по умолчанию ----------

    /**
     * Раскладка по умолчанию. Тиры: T0..T2 в эпоху появления здания и по два новых тира
     * в каждой следующей эпохе. Цены: еда + ресурс эпохи тира (+ ресурс прошлой эпохи).
     */
    public static BaseLayoutConfig CreateDefault(IReadOnlyList<Epoch> epochs) {
        var layout = CreateInstance<BaseLayoutConfig>();
        layout.name = "Default Base Layout";
        layout.columns = 6;
        layout.rows = 3;
        layout.buildings = CreateDefaultBuildings(epochs ?? Array.Empty<Epoch>()).ToArray();
        return layout;
    }

    private static readonly (string asset, string name, ResourceType resource, string description)[] Mines = {
        ("Flint Quarry", "Каменоломня", ResourceType.Flint, "Добывает"),
        ("Bronze Foundry", "Литейная", ResourceType.Bronze, "Выплавляет"),
        ("Iron Mine", "Железный рудник", ResourceType.Iron, "Добывает"),
        ("Saltpeter Works", "Селитряница", ResourceType.Saltpeter, "Добывает"),
        ("Coal Mine", "Угольная шахта", ResourceType.Coal, "Добывает"),
        ("Oil Well", "Нефтяная вышка", ResourceType.Oil, "Добывает"),
        ("Uranium Mine", "Урановый рудник", ResourceType.Uranium, "Добывает"),
        ("Chip Factory", "Завод микросхем", ResourceType.Microchips, "Производит"),
    };

    public static List<BuildingConfig> CreateDefaultBuildings(IReadOnlyList<Epoch> epochs) {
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
            b.tiers = Tiers(epochs, 0, 20, t => t == 0 ? default : new BuildingBonus {
                unitHealth = 0.05f, unitDamage = 0.05f, unitAttackSpeed = t % 4 == 0 ? 0.05f : 0f,
            });
            if (i == 0) {
                b.specializations = new[] {
                    Spec("Ветераны", "Точные и опасные удары", 
                        new BuildingBonus { unitDamage = 0.1f, unitCritChance = 0.1f }),
                    Spec("Стражи", "Крепкие защитники", new BuildingBonus { unitHealth = 0.3f }),
                };
            } else if (i == 1) {
                b.specializations = new[] {
                    Spec("Натиск", "Быстрые и яростные",
                        new BuildingBonus { unitMoveSpeed = 0.2f, unitAttackSpeed = 0.1f }),
                    Spec("Закалка", "Живучие бойцы",
                        new BuildingBonus { unitHealth = 0.25f, unitDamage = 0.1f }),
                };
            }

            list.Add(b);
        }

        var towers = Create("Towers", "Мастерская башен", BuildingKind.Towers, new Vector2Int(4, 0),
            new Color(0.5f, 0.5f, 0.55f));
        towers.description = "Открывает слоты, строит и сносит турели. Улучшения усиливают все турели.";
        towers.tiers = Tiers(epochs, 0, 25, t => t == 0 ? default : new BuildingBonus {
            turretDamage = 0.06f,
            turretAttackSpeed = t % 2 == 1 ? 0.04f : 0f,
            turretRange = t % 2 == 0 ? 0.04f : 0f,
        });
        towers.specializations = new[] {
            Spec("Дальнобойные", "Башни бьют дальше", new BuildingBonus { turretRange = 0.25f }),
            Spec("Тяжёлые снаряды", "Башни бьют больнее", new BuildingBonus { turretDamage = 0.35f }),
        };
        list.Add(towers);

        var architect = Create("Architect", "Архитектор", BuildingKind.Architect, new Vector2Int(5, 0),
            new Color(0.55f, 0.4f, 0.65f));
        architect.description = "Заказ бонусных и уникальных зданий. Улучшения открывают новые проекты.";
        architect.tiers = Tiers(epochs, 0, 40, _ => default);
        list.Add(architect);

        // Лазарет: выжившие после боя не лечатся сами, их лечат здесь за еду; тиры снижают цену лечения
        var infirmary = Create("Infirmary", "Лазарет", BuildingKind.Infirmary, new Vector2Int(4, 2),
            new Color(0.85f, 0.45f, 0.5f));
        infirmary.description = $"Лечит раненых юнитов на поле за {Icon(ResourceType.Food)}. " +
                                "Выжившие после боя сами не восстанавливаются.";
        infirmary.healCostShare = 0.5f;
        infirmary.tiers = Tiers(epochs, 0, 30, t => t == 0 ? default : new BuildingBonus {
            healDiscount = t <= 2 ? 0.1f : 0.05f,
        });
        list.Add(infirmary);

        // Еда: охотничьи угодья с каменного века, ферма с античности
        var hunting = Create("Hunting Grounds", "Охотничьи угодья", BuildingKind.Economy, new Vector2Int(0, 1),
            new Color(0.45f, 0.6f, 0.3f));
        hunting.description = $"Добывает {Icon(ResourceType.Food)} охотой.";
        hunting.resource = ResourceType.Food;
        hunting.tiers = Tiers(epochs, 0, 20, t => new BuildingBonus { income = t == 0 ? 5 : 3 });
        list.Add(hunting);

        var farm = Create("Farm", "Ферма", BuildingKind.Economy, new Vector2Int(1, 1), new Color(0.85f, 0.75f, 0.35f));
        farm.description = $"Выращивает {Icon(ResourceType.Food)}.{Since(epochs, 1)}";
        farm.resource = ResourceType.Food;
        farm.availableFromEpoch = EpochAt(epochs, 1);
        farm.tiers = Tiers(epochs, 1, 30, t => new BuildingBonus { income = t == 0 ? 8 : 4 });
        list.Add(farm);

        // Уникальный ресурс каждой эпохи
        var cells = new[] {
            new Vector2Int(2, 1), new Vector2Int(3, 1), new Vector2Int(4, 1), new Vector2Int(5, 1),
            new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), new Vector2Int(3, 2),
        };
        for (var i = 0; i < Mines.Length; i++) {
            var (asset, displayName, resource, description) = Mines[i];
            var epoch = ResourceUtility.EpochIndex(resource);
            var mine = Create(asset, displayName, BuildingKind.Economy, cells[i],
                Color.Lerp(new Color(0.55f, 0.5f, 0.45f), new Color(0.3f, 0.75f, 0.85f), i / 7f));
            mine.description = $"{description} {Icon(resource)}.{Since(epochs, epoch)}";
            mine.resource = resource;
            mine.availableFromEpoch = EpochAt(epochs, epoch);
            // Ресурса новой эпохи нужно ~10-12 на каждое улучшение: добыча эпохи должна давать ~15-18 за раунд
            // к середине эпохи (подобрано симуляцией ИИ против ИИ). Кремень — первая эпоха, улучшения дешевле.
            mine.tiers = Tiers(epochs, epoch, 25, t => new BuildingBonus {
                income = epoch == 0 ? (t == 0 ? 6 : t <= 2 ? 3 : 2) : (t == 0 ? 8 : t <= 2 ? 5 : 2),
            });
            list.Add(mine);
        }

        var banner = Create("Banner", "Знамя", BuildingKind.Bonus, default, new Color(0.8f, 0.25f, 0.25f));
        banner.description = "Воодушевляет всех юнитов.";
        banner.bonusPosition = new Vector2(-19f, 5f);
        banner.requiredArchitectTier = 0;
        banner.tiers = Tiers(epochs, 0, 60, _ => new BuildingBonus { unitDamage = 0.03f });
        list.Add(banner);

        var temple = Create("Temple", "Храм", BuildingKind.Bonus, default, new Color(0.9f, 0.9f, 0.75f));
        temple.description = "Благословение: все юниты крепче.";
        temple.bonusPosition = new Vector2(19f, 5f);
        temple.requiredArchitectTier = 1;
        temple.tiers = Tiers(epochs, 0, 100, _ => new BuildingBonus { unitHealth = 0.04f });
        list.Add(temple);

        var treasury = Create("Treasury", "Амбар", BuildingKind.Bonus, default, new Color(0.95f, 0.8f, 0.3f));
        treasury.description = $"Дополнительная {Icon(ResourceType.Food)} после каждого боя.";
        treasury.resource = ResourceType.Food;
        treasury.bonusPosition = new Vector2(-19f, 10f);
        treasury.requiredArchitectTier = 2;
        treasury.tiers = Tiers(epochs, 0, 120, t => new BuildingBonus { income = t == 0 ? 10 : 5 });
        list.Add(treasury);

        return list;
    }

    /** Иконка ресурса в описании (TMP-спрайт, см. ResourceIcons в представлении). */
    private static string Icon(ResourceType type) => $"<sprite name=\"{type}\">";

    /** " Доступно с эпохи: Античность." (пусто для первой эпохи или без ассетов эпох). */
    private static string Since(IReadOnlyList<Epoch> epochs, int index) {
        var epoch = EpochAt(epochs, index);
        return index > 0 && epoch != null ? $" Доступно с эпохи: {epoch.Name}." : "";
    }

    private static Epoch EpochAt(IReadOnlyList<Epoch> epochs, int index) {
        return index >= 0 && index < epochs.Count ? epochs[index] : null;
    }

    /** Эпоха тира: T0..T2 — эпоха появления здания, дальше по два тира на эпоху. */
    public static int TierEpoch(int firstEpoch, int tier) {
        return firstEpoch + (tier <= 2 ? 0 : (tier - 1) / 2);
    }

    private static BuildingTier[] Tiers(IReadOnlyList<Epoch> epochs, int firstEpoch, int baseFood,
        Func<int, BuildingBonus> bonusFor) {
        var epochCount = Mathf.Max(1, epochs.Count);
        var count = 3 + 2 * Mathf.Max(0, epochCount - 1 - firstEpoch);
        var tiers = new BuildingTier[count];
        for (var t = 0; t < count; t++) {
            var epoch = TierEpoch(firstEpoch, t);
            var extra = new List<ResourceAmount>();
            if (t > 0) {
                extra.Add(new ResourceAmount(ResourceUtility.ForEpoch(epoch), 4 + 2 * t));
                if (epoch > 0) extra.Add(new ResourceAmount(ResourceUtility.ForEpoch(epoch - 1), 2 + t));
            } else if (firstEpoch > 0) {
                // Постройка здания новой эпохи стоит ресурс прошлой
                extra.Add(new ResourceAmount(ResourceUtility.ForEpoch(firstEpoch - 1), 5));
            }

            tiers[t] = new BuildingTier {
                cost = baseFood * (t + 1),
                extraCost = extra.ToArray(),
                requiredEpoch = t == 0 ? null : EpochAt(epochs, epoch),
                bonus = bonusFor(t),
            };
        }

        return tiers;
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

    private static BuildingSpecialization Spec(string specName, string description, BuildingBonus bonus) {
        return new BuildingSpecialization {
            name = specName, description = description, cost = 150,
            extraCost = new[] { new ResourceAmount(ResourceType.Flint, 10) }, bonus = bonus,
        };
    }
}
