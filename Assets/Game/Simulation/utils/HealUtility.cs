using UnityEngine;

public static class HealUtility {
    /**
     * Лечение юнита. Если юнит под статусом Linked, часть лечения уходит связанным юнитам.
     */
    public static void Heal(Frame fr, UnitState unit, int amount, int sourceEntityId = 0) {
        if (!unit.IsAlive || amount <= 0) return;

        var kept = LinkUtility.Share(fr, unit, amount, (partner, share) => AddHealth(fr, partner, share, sourceEntityId));
        var before = unit.Health;
        AddHealth(fr, unit, kept, sourceEntityId);
        SimLog.Log(LogCategory.Heal, $"{SimLog.Name(unit)} лечится на {kept} (из {amount}): HP {before} -> {SimLog.Hp(unit)}");
    }

    private static void AddHealth(Frame fr, UnitState unit, int amount, int sourceEntityId) {
        if (!unit.IsAlive || amount <= 0) return;
        var before = unit.Health;
        unit.Health = Mathf.Min(unit.MaxHealth, unit.Health + amount);
        BattleStatsUtility.Heal(fr, unit, sourceEntityId, unit.Health - before);
    }
}

public static class LinkUtility {
    /**
     * Делит величину (урон или лечение) между юнитом и связанными с ним юнитами:
     * связаны юниты с тем же статусом Linked (тот же конфиг и тот же источник).
     * Доля LinkShare делится поровну между партнёрами, остаток возвращается.
     */
    public static int Share(Frame fr, UnitState unit, int amount, System.Action<UnitState, int> applyToPartner) {
        if (amount <= 0 || !unit.Statuses.Linked) return amount;

        var statuses = unit.Statuses.Statuses;
        for (var i = 0; i < statuses.Count; i++) {
            var link = statuses[i];
            if (link.Spec.Type != StatusEffectType.Linked) continue;

            var partners = 0;
            foreach (var pair in fr.Units) {
                if (IsPartner(pair.Value, unit, link)) partners++;
            }

            if (partners == 0) continue;

            var shared = Mathf.RoundToInt(amount * Mathf.Clamp01(link.Spec.LinkShare));
            if (shared <= 0) return amount;

            var perPartner = shared / partners;
            var remainder = shared - perPartner * partners;
            foreach (var pair in fr.Units) {
                var partner = pair.Value;
                if (!IsPartner(partner, unit, link)) continue;

                var portion = perPartner + (remainder > 0 ? 1 : 0);
                if (remainder > 0) remainder--;
                if (portion <= 0) continue;

                SimLog.Log(LogCategory.Status,
                    $"Связь [{link.Spec.Name}]: {portion} из {amount} передано от {SimLog.Name(unit)} к {SimLog.Name(partner)}");
                applyToPartner(partner, portion);
            }

            // Учитываем только первую связь, чтобы урон не делился многократно
            return amount - shared;
        }

        return amount;
    }

    private static bool IsPartner(UnitState other, UnitState unit, ActiveStatus link) {
        if (other == unit || !other.IsAlive || !other.Statuses.Linked) return false;

        var otherLink = other.Statuses.Find(link.Spec.Id);
        return otherLink != null && otherLink.SourceEntityId == link.SourceEntityId;
    }
}
