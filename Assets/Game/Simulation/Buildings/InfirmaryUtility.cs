using UnityEngine;

/**
 * Лечение в лазарете: выжившие после боя юниты не восстанавливаются сами, их лечат за еду.
 * Цена юнита = цена юнита в еде x доля недостающего здоровья x healCostShare x (1 - скидка тиров).
 */
public static class InfirmaryUtility {
    // Скидка не может сделать лечение бесплатным
    private const float MaxDiscount = 0.8f;

    public static BuildingConfig Infirmary(Frame fr) => fr.Layout.FindFirst(BuildingKind.Infirmary);

    public static bool IsAvailable(Frame fr, BaseState baseState) {
        return BuildingUtility.IsActive(fr, baseState, Infirmary(fr));
    }

    /** Множитель цены лечения: healCostShare x (1 - скидка тиров). */
    public static float CostFactor(Frame fr, BaseState baseState) {
        var infirmary = Infirmary(fr);
        if (infirmary == null) return 0f;
        var discount = BuildingUtility.TotalBonus(infirmary, BuildingUtility.StateOf(baseState, infirmary)).healDiscount;
        return Mathf.Max(0f, infirmary.healCostShare) * (1f - Mathf.Clamp(discount, 0f, MaxDiscount));
    }

    /** Полная цена лечения всех раненых юнитов команды (в еде). */
    public static int Price(Frame fr, BaseState baseState) {
        return Price(fr, baseState, out _, out _);
    }

    public static int Price(Frame fr, BaseState baseState, out int wounded, out int missingHealth) {
        wounded = 0;
        missingHealth = 0;
        var factor = CostFactor(fr, baseState);
        var price = 0f;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsWounded(unit, baseState.Team)) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;
            wounded++;
            var missing = unit.MaxHealth - unit.Health;
            missingHealth += missing;
            price += config.cost * (missing / (float)unit.MaxHealth) * factor;
        }

        return wounded == 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(price));
    }

    /**
     * Лечит всех раненых. Не хватает еды — тратит всю и лечит каждого на одну и ту же долю недостающего.
     * Возвращает потраченную еду.
     */
    public static int HealAll(Frame fr, BaseState baseState) {
        if (!IsAvailable(fr, baseState)) return 0;
        var price = Price(fr, baseState);
        if (price <= 0 || baseState.Resources <= 0) return 0;

        var paid = Mathf.Min(price, baseState.Resources);
        var share = paid / (float)price;
        baseState.Resources -= paid;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!IsWounded(unit, baseState.Team)) continue;
            var missing = unit.MaxHealth - unit.Health;
            unit.Health = paid >= price ? unit.MaxHealth : Mathf.Min(unit.MaxHealth, unit.Health + Mathf.CeilToInt(missing * share));
        }

        SimLog.Log(LogCategory.Phase, $"{baseState.Team}: лазарет лечит на {share:P0} за {paid} еды");
        return paid;
    }

    private static bool IsWounded(UnitState unit, Team team) {
        return unit.IsAlive && unit.Team == team && !unit.Temporary && unit.Health < unit.MaxHealth;
    }
}
