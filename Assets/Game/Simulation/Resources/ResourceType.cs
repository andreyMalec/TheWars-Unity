using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/**
 * Ресурсы. Еда — базовая, остальные уникальны для эпохи (порядок = порядок эпох):
 * Каменный век — кремень, Античность — бронза, Средневековье — железо, Порох — селитра,
 * Индустриальная — уголь, Дизельпанк — нефть, Современность — уран, Киберпанк — микросхемы.
 * Ресурсы прошлых эпох продолжают добываться и входят в цены.
 */
public enum ResourceType {
    Food,
    Flint,
    Bronze,
    Iron,
    Saltpeter,
    Coal,
    Oil,
    Uranium,
    Microchips,
}

[Serializable]
public struct ResourceAmount {
    public ResourceType type;
    public int amount;

    public ResourceAmount(ResourceType type, int amount) {
        this.type = type;
        this.amount = amount;
    }
}

/** Цена: еда + дополнительные ресурсы. */
public readonly struct Price {
    public readonly int Food;
    public readonly ResourceAmount[] Extra;

    public Price(int food, ResourceAmount[] extra = null) {
        Food = food;
        Extra = extra ?? Array.Empty<ResourceAmount>();
    }

    public int Amount(ResourceType type) {
        var total = type == ResourceType.Food ? Food : 0;
        for (var i = 0; i < Extra.Length; i++) {
            if (Extra[i].type == type) total += Extra[i].amount;
        }

        return total;
    }

    public bool IsFree {
        get {
            if (Food > 0) return false;
            for (var i = 0; i < Extra.Length; i++) {
                if (Extra[i].amount > 0) return false;
            }

            return true;
        }
    }

    /** "20 еды, 5 кремня" (несколько штук — умноженная цена). */
    public string Describe(int times = 1) {
        if (IsFree) return "бесплатно";
        var parts = new List<string>();
        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType))) {
            var amount = Amount(type) * times;
            if (amount > 0) parts.Add($"{amount} {ResourceUtility.ShortName(type)}");
        }

        return string.Join(", ", parts);
    }
}

/** Склад ресурсов базы. */
public sealed class ResourceBank {
    public static readonly int Count = Enum.GetValues(typeof(ResourceType)).Length;

    private readonly int[] _amounts = new int[Count];

    public int this[ResourceType type] {
        get => _amounts[(int)type];
        set => _amounts[(int)type] = Mathf.Max(0, value);
    }

    public void Add(ResourceType type, int amount) {
        this[type] += amount;
    }

    public bool CanAfford(in Price price, int times = 1) {
        if (times <= 0) return true;
        for (var i = 0; i < Count; i++) {
            if (_amounts[i] < price.Amount((ResourceType)i) * times) return false;
        }

        return true;
    }

    public bool TryPay(in Price price, int times = 1) {
        if (!CanAfford(price, times)) return false;
        for (var i = 0; i < Count; i++) {
            _amounts[i] -= price.Amount((ResourceType)i) * times;
        }

        return true;
    }

    /** Сколько раз можно оплатить цену (limit — для бесплатных). */
    public int MaxAffordable(in Price price, int limit = 999) {
        var max = limit;
        for (var i = 0; i < Count; i++) {
            var cost = price.Amount((ResourceType)i);
            if (cost > 0) max = Mathf.Min(max, _amounts[i] / cost);
        }

        return max;
    }

    /** Что не хватает: "кремня 3/5". Пустая строка — хватает всего. */
    public string Missing(in Price price, int times = 1) {
        var sb = new StringBuilder();
        for (var i = 0; i < Count; i++) {
            var type = (ResourceType)i;
            var need = price.Amount(type) * times;
            if (_amounts[i] >= need) continue;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append($"{ResourceUtility.ShortName(type)} {_amounts[i]}/{need}");
        }

        return sb.ToString();
    }
}

public static class ResourceUtility {
    private static readonly string[] Names = {
        "Еда", "Кремень", "Бронза", "Железо", "Селитра", "Уголь", "Нефть", "Уран", "Микросхемы",
    };

    // Для цен: "20 еды", "5 кремня"
    private static readonly string[] Genitive = {
        "еды", "кремня", "бронзы", "железа", "селитры", "угля", "нефти", "урана", "микросхем",
    };

    public static string Name(ResourceType type) => Names[(int)type];
    public static string ShortName(ResourceType type) => Genitive[(int)type];

    /** Индекс эпохи, в которой появляется ресурс (-1 — еда, есть всегда). */
    public static int EpochIndex(ResourceType type) => (int)type - 1;

    /** Уникальный ресурс эпохи с индексом (если для эпохи нет ресурса — еда). */
    public static ResourceType ForEpoch(int epochIndex) {
        var index = epochIndex + 1;
        return index >= 1 && index < ResourceBank.Count ? (ResourceType)index : ResourceType.Food;
    }

    public static bool IsUnlocked(Frame fr, BaseState baseState, ResourceType type) {
        var epochIndex = EpochIndex(type);
        return epochIndex < 0 || BuildingUtility.EpochIndex(fr, baseState.Epoch) >= epochIndex;
    }

    public static Price PriceOf(UnitConfig config) => new(config.cost, config.extraCost);
    public static Price PriceOf(TurretConfig config) => new(config.cost, config.extraCost);
    public static Price PriceOf(in BuildingTier tier) => new(tier.cost, tier.extraCost);
    public static Price PriceOf(in BuildingSpecialization spec) => new(spec.cost, spec.extraCost);
}
