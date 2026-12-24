using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/** Назначение здания на базе. */
public enum BuildingKind {
    // Найм юнитов одного EntityType
    Units,
    // Все башни (слоты турелей)
    Towers,
    // Заказ бонусных/уникальных зданий
    Architect,
    // Добыча одного ресурса
    Economy,
    // Бонусное/уникальное здание: заказывается у архитектора, стоит вне сетки
    Bonus,
    // Лазарет: за еду лечит раненых юнитов на поле (выжившие после боя не лечатся сами)
    Infirmary,
}

/** Бонус здания. Бонусы тиров суммируются (T0 + T1 + ... + специализация). */
[Serializable]
public struct BuildingBonus {
    [Tooltip("+доля здоровья юнитов (0.1 = +10%)")] public float unitHealth;
    [Tooltip("+доля урона юнитов")] public float unitDamage;
    [Tooltip("+доля скорости атаки юнитов")] public float unitAttackSpeed;
    [Tooltip("+доля скорости движения юнитов")] public float unitMoveSpeed;
    [Tooltip("+шанс крита юнитов (0.05 = +5%)")] public float unitCritChance;
    [Tooltip("Способности, которые получают юниты (параметры берутся из конфига юнита)")]
    public UnitAbility unitAbilities;
    [Tooltip("+доля урона турелей")] public float turretDamage;
    [Tooltip("+доля дальности турелей")] public float turretRange;
    [Tooltip("+доля скорости атаки турелей")] public float turretAttackSpeed;
    [Tooltip("+дохода за фазу в ресурсе здания (BuildingConfig.resource)")] public int income;
    [Tooltip("Скидка на лечение в лазарете (0.1 = -10% цены)")] public float healDiscount;

    public static BuildingBonus operator +(BuildingBonus a, BuildingBonus b) {
        return new BuildingBonus {
            unitHealth = a.unitHealth + b.unitHealth,
            unitDamage = a.unitDamage + b.unitDamage,
            unitAttackSpeed = a.unitAttackSpeed + b.unitAttackSpeed,
            unitMoveSpeed = a.unitMoveSpeed + b.unitMoveSpeed,
            unitCritChance = a.unitCritChance + b.unitCritChance,
            unitAbilities = a.unitAbilities | b.unitAbilities,
            turretDamage = a.turretDamage + b.turretDamage,
            turretRange = a.turretRange + b.turretRange,
            turretAttackSpeed = a.turretAttackSpeed + b.turretAttackSpeed,
            income = a.income + b.income,
            healDiscount = a.healDiscount + b.healDiscount,
        };
    }

    public bool IsEmpty =>
        unitHealth == 0f && unitDamage == 0f && unitAttackSpeed == 0f && unitMoveSpeed == 0f &&
        unitCritChance == 0f && unitAbilities == UnitAbility.None && turretDamage == 0f && turretRange == 0f && turretAttackSpeed == 0f &&
        income == 0 && healDiscount == 0f;

    /** Текстовое описание для интерфейса: "+10% здоровья, +5% урона". incomeLabel — подпись ресурса дохода. */
    public string Describe(string incomeLabel = null) {
        if (IsEmpty) return "без бонуса";
        var parts = new List<string>();
        AddPercent(parts, unitHealth, "здоровья");
        AddPercent(parts, unitDamage, "урона");
        AddPercent(parts, unitAttackSpeed, "скорости атаки");
        AddPercent(parts, unitMoveSpeed, "скорости");
        AddPercent(parts, unitCritChance, "шанса крита");
        if (unitAbilities != UnitAbility.None) parts.Add($"способности: {unitAbilities}");
        AddPercent(parts, turretDamage, "урона башен");
        AddPercent(parts, turretRange, "дальности башен");
        AddPercent(parts, turretAttackSpeed, "скорости атаки башен");
        if (healDiscount != 0f) parts.Add($"-{Mathf.RoundToInt(healDiscount * 100f)}% цены лечения");
        if (income != 0) parts.Add($"{(income > 0 ? "+" : "")}{income}{incomeLabel ?? " добычи"} за бой");
        return string.Join(", ", parts);
    }

    private static void AddPercent(List<string> parts, float value, string label) {
        if (Mathf.Approximately(value, 0f)) return;
        var percent = Mathf.RoundToInt(value * 100f);
        parts.Add($"{(percent > 0 ? "+" : "")}{percent}% {label}");
    }
}

/** Тир здания: T0 — постройка, дальше улучшения; с каждой эпохой открываются ещё два (requiredEpoch). */
[Serializable]
public struct BuildingTier {
    [Tooltip("Цена в еде")]
    public int cost;
    [Tooltip("Дополнительная цена в ресурсах эпох")]
    public ResourceAmount[] extraCost;
    [Tooltip("Тир доступен с этой эпохи базы (пусто — сразу)")]
    public Epoch requiredEpoch;
    public BuildingBonus bonus;
}

/** Специализация: выбирается одна, начиная с specializationMinTier; сбрасывается при смене эпохи. */
[Serializable]
public struct BuildingSpecialization {
    public string name;
    [TextArea] public string description;
    [Tooltip("Цена в еде")]
    public int cost;
    [Tooltip("Дополнительная цена в ресурсах эпох")]
    public ResourceAmount[] extraCost;
    [Tooltip("Эпоха, в которой доступна специализация (пусто — в любой). При смене эпохи выбранная специализация сбрасывается")]
    public Epoch epoch;
    public BuildingBonus bonus;
}

[CreateAssetMenu(menuName = "Game/Config/Building Config")]
public sealed class BuildingConfig : ScriptableObject, EntityConfig {
    [NonSerialized] private ConfigId _id;

    public ConfigId id {
        get {
            if (_id.Value == 0) _id = ConfigId.ForObject(this);
            return _id;
        }
    }

    public string displayName;
    [TextArea] public string description;
    public BuildingKind kind;

    [Tooltip("Для Units: тип юнитов, которых нанимает здание")]
    public EntityType unitType;

    [Tooltip("Для Economy и Bonus: ресурс, в котором идёт доход (бонус income)")]
    public ResourceType resource;

    [Header("Placement")]
    [Tooltip("Клетка сетки базы (column, row); row 0 — ближе к полю. Для Bonus не используется")]
    public Vector2Int cell;

    [Tooltip("Для Bonus: позиция относительно центра базы (для правой команды зеркалится)")]
    public Vector2 bonusPosition;

    [Tooltip("Для Bonus: минимальный тир архитектора, с которого здание можно заказать")]
    public int requiredArchitectTier;

    [Tooltip("Для Infirmary: цена полного лечения юнита — доля его цены в еде (до скидок тиров)")]
    public float healCostShare = 0.5f;

    [Header("Epochs (пусто — без ограничения)")]
    [Tooltip("Здание видно начиная с этой эпохи")]
    public Epoch availableFromEpoch;

    [Tooltip("Здание видно до этой эпохи включительно")]
    public Epoch availableUntilEpoch;

    [Header("Tiers")]
    [Tooltip("tiers[0] — постройка (T0), дальше T1, T2...")]
    public BuildingTier[] tiers = Array.Empty<BuildingTier>();

    [Tooltip("Специализации (на выбор, одна). Пусто — у здания нет специализации")]
    public BuildingSpecialization[] specializations = Array.Empty<BuildingSpecialization>();

    [Tooltip("С какого тира можно выбрать специализацию")]
    public int specializationMinTier = 2;

    [Header("View")]
    public Color color = new Color(0.55f, 0.55f, 0.6f, 1f);
    [Tooltip("Необязательно: модель построенного здания. Без неё рисуется плашка с подписью")]
    public GameObject prefab;
    public Sprite icon;

    public int MaxTier => Mathf.Max(0, (tiers?.Length ?? 0) - 1);
    public bool HasSpecializations => specializations != null && specializations.Length > 0;

    /** Специализация доступна в эпохе (пустая эпоха — в любой). */
    public bool IsSpecializationAvailable(int index, Epoch currentEpoch) {
        if (!HasSpecializations || index < 0 || index >= specializations.Length) return false;
        var epoch = specializations[index].epoch;
        return epoch == null || epoch == currentEpoch;
    }

    public bool HasSpecializationsFor(Epoch currentEpoch) {
        if (!HasSpecializations) return false;
        for (var i = 0; i < specializations.Length; i++) {
            if (IsSpecializationAvailable(i, currentEpoch)) return true;
        }

        return false;
    }

    public string Name => string.IsNullOrEmpty(displayName) ? name : displayName;

    public static string TierName(int tier) => $"T{tier}";
}
