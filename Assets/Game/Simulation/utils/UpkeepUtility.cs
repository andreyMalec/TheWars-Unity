using System.Collections.Generic;
using UnityEngine;

/**
 * Содержание армии: после каждого боя за каждого юнита на поле платится доля его цены в еде
 * (World.armyUpkeepShare). Призванные и временные юниты бесплатны.
 * Не хватает еды — еда обнуляется, а неоплаченные юниты дезертируют (самые дешёвые первыми).
 * Так армия победителя не может расти бесконечно: её размер ограничен доходом.
 */
public static class UpkeepUtility {
    public const float DefaultShare = 0.25f;

    private static readonly List<UnitState> Units = new();

    public static float Share(World world) => world.armyUpkeepShare > 0f ? world.armyUpkeepShare : DefaultShare;

    /** Содержание одного юнита за раунд (не меньше 1 еды). */
    public static int Of(World world, UnitConfig config) {
        return config == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(config.cost * Share(world)));
    }

    /** Содержание всей армии команды за раунд. */
    public static int Total(Frame fr, World world, Team team) {
        var total = 0;
        foreach (var pair in fr.Units) {
            if (!Pays(pair.Value, team)) continue;
            total += Of(world, fr.FindConfig<UnitConfig>(pair.Value.ConfigId));
        }

        return total;
    }

    /** Списывает содержание. Возвращает число дезертировавших юнитов. */
    public static int Charge(Simulation s, Frame fr, BaseState baseState) {
        var total = Total(fr, s.World, baseState.Team);
        if (total <= 0) return 0;

        if (baseState.Resources >= total) {
            baseState.Resources -= total;
            SimLog.Log(LogCategory.Phase, $"{baseState.Team}: содержание армии {total} еды");
            return 0;
        }

        var unpaid = total - baseState.Resources;
        baseState.Resources = 0;

        // Неоплаченные уходят: самые дешёвые первыми, при равной цене — младший id (детерминированно)
        Units.Clear();
        foreach (var pair in fr.Units) {
            if (Pays(pair.Value, baseState.Team)) Units.Add(pair.Value);
        }

        Units.Sort((a, b) => {
            var byCost = Of(s.World, fr.FindConfig<UnitConfig>(a.ConfigId))
                .CompareTo(Of(s.World, fr.FindConfig<UnitConfig>(b.ConfigId)));
            return byCost != 0 ? byCost : a.Id.CompareTo(b.Id);
        });

        var deserted = 0;
        for (var i = 0; i < Units.Count && unpaid > 0; i++) {
            unpaid -= Of(s.World, fr.FindConfig<UnitConfig>(Units[i].ConfigId));
            fr.RemoveUnit(Units[i].Id);
            deserted++;
        }

        Units.Clear();
        SimLog.Log(LogCategory.Phase, $"{baseState.Team}: не хватило еды на содержание {total}, ушло юнитов: {deserted}");
        return deserted;
    }

    private static bool Pays(UnitState unit, Team team) {
        return unit.IsAlive && unit.Team == team && !unit.IsSummoned && !unit.Temporary;
    }
}
