using UnityEngine;

/**
 * Богатство сторон и камбэк-множитель награды за убийство.
 * Богатство = запас (еда + ресурсы эпох с весом) + стоимость живой армии + вложенное в здания.
 */
public static class EconomyUtility {
    public const float DefaultKillRewardShare = 1f;
    public const float DefaultComebackStrength = 1f;
    public const float DefaultComebackMin = 0.5f;
    public const float DefaultComebackMax = 3f;
    public const float DefaultComebackIncomeStrength = 0.5f;
    public const float DefaultComebackIncomeMax = 1f;
    // Ресурсы эпох дефицитнее еды
    public const int EpochResourceWeight = 3;
    // Сглаживание: в самом начале, когда у всех почти ничего нет, множитель не скачет
    public const int WorthSmoothing = 100;

    public static int Value(in Price price) {
        var value = price.Food;
        foreach (var extra in price.Extra) value += extra.amount * EpochResourceWeight;
        return value;
    }

    /** Богатство стороны: запас + армия на поле и в руке + постройки. */
    public static int NetWorth(Frame fr, BaseState baseState) {
        var worth = 0;
        for (var r = 0; r < ResourceBank.Count; r++) {
            var type = (ResourceType)r;
            worth += baseState.Bank[type] * (type == ResourceType.Food ? 1 : EpochResourceWeight);
        }

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.IsSummoned) continue;
            var team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
            if (team != baseState.Team) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config != null) worth += Value(ResourceUtility.PriceOf(config));
        }

        var hand = baseState.Hand.Entries;
        for (var i = 0; i < hand.Count; i++) {
            var config = fr.FindConfig<UnitConfig>(hand[i].UnitConfigId);
            if (config != null) worth += Value(ResourceUtility.PriceOf(config)) * hand[i].Count;
        }

        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            var state = baseState.FindBuilding(building.id);
            if (state == null || !state.IsBuilt || building.tiers == null) continue;
            for (var t = 0; t <= state.Tier && t < building.tiers.Length; t++) {
                worth += Value(ResourceUtility.PriceOf(building.tiers[t]));
            }

            if (state.IsSpecialized && state.Specialization < building.specializations.Length) {
                worth += Value(ResourceUtility.PriceOf(building.specializations[state.Specialization]));
            }
        }

        return worth;
    }

    /** Множитель награды убийце: больше, если жертва богаче, меньше — если беднее. */
    public static float ComebackMultiplier(World world, int killerWorth, int victimWorth) {
        var strength = world.comebackStrength > 0f ? world.comebackStrength : DefaultComebackStrength;
        var min = world.comebackMin > 0f ? world.comebackMin : DefaultComebackMin;
        var max = world.comebackMax > 0f ? world.comebackMax : DefaultComebackMax;
        var ratio = (victimWorth + WorthSmoothing) / (float)(killerWorth + WorthSmoothing);
        return Mathf.Clamp(1f + strength * (ratio - 1f), min, Mathf.Max(min, max));
    }

    public static float ComebackMultiplier(Simulation s, Frame fr, BaseState killer, BaseState victim) {
        return ComebackMultiplier(s.World, NetWorth(fr, killer), NetWorth(fr, victim));
    }

    /**
     * Надбавка к доходу еды более бедной стороны (доля дохода): сила * (богатство противника / своё - 1),
     * не больше максимума. Богатая или равная сторона надбавки не получает.
     */
    public static float ComebackIncomeBonus(World world, int ownWorth, int enemyWorth) {
        var strength = world.comebackIncomeStrength > 0f ? world.comebackIncomeStrength : DefaultComebackIncomeStrength;
        var max = world.comebackIncomeMax > 0f ? world.comebackIncomeMax : DefaultComebackIncomeMax;
        var ratio = (enemyWorth + WorthSmoothing) / (float)(ownWorth + WorthSmoothing);
        return Mathf.Clamp(strength * (ratio - 1f), 0f, max);
    }

    public static float KillRewardShare(World world) {
        return world.killRewardShare > 0f ? world.killRewardShare : DefaultKillRewardShare;
    }
}
