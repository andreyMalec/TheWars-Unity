using System.Collections.Generic;

/**
 * Какие трупы юнит может использовать способностями прямо сейчас:
 *   - Пожиратель трупов: любой труп, если юнит ранен и поглощение готово;
 *   - Воскрешатель: куча с подходящим трупом союзника, если воскрешение готово;
 *   - триггер "при пересечении трупа" с oncePerEntity (Мародёр): труп, который ещё не засчитан.
 * Пока такой труп есть, юнит идёт к ближайшему из них в приоритете над атакой (TargetSystem).
 */
public static class CorpseInteractionUtility {
    // Запас к дистанции касания: юнит может не дойти до центра кучи (гора, другие юниты)
    public const float TouchTolerance = 0.25f;

    private static readonly List<AbilityTriggerRuntime> CrossingRuntimes = new();

    public static bool TryFindCorpse(Frame fr, UnitState unit, UnitConfig config, out CorpseState best, out string reason) {
        best = null;
        reason = null;
        if (config == null || !unit.IsAlive) return false;
        // Страх и очарование управляют движением сами
        if (unit.Statuses.Feared || unit.CharmedByStatus) return false;

        var abilities = unit.Abilities;
        var canEat = abilities.Has(UnitAbility.CorpseEater) && unit.Health < unit.MaxHealth &&
                     fr.Tick >= abilities.CorpseEatReadyTick && !unit.Statuses.BlocksAttack;

        UnitConfig resurrecter = null;
        if (abilities.Has(UnitAbility.Resurrecter) && fr.Tick >= abilities.ResurrectReadyTick) {
            resurrecter = abilities.ParamsFor(UnitAbility.Resurrecter, config);
        }

        CollectCrossingRuntimes(unit, config);

        if (!canEat && resurrecter == null && CrossingRuntimes.Count == 0) return false;

        var team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Corpses) {
            var corpse = pair.Value;
            if (corpse.Health <= 0 || !corpse.HasParts) continue;

            var distanceSqr = corpse.Position.FlatSqrDistanceTo(unit.Position);
            if (distanceSqr >= bestDistanceSqr) continue;

            string why = null;
            if (canEat) {
                why = "поглощение";
            } else if (resurrecter != null &&
                       CorpseUtility.HasPart(corpse, part => CanResurrect(fr, part, team, resurrecter))) {
                why = "воскрешение";
            } else if (WantsToCross(unit, corpse)) {
                why = "пересечение";
            }

            if (why == null) continue;

            best = corpse;
            reason = why;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    public static bool CanResurrect(Frame fr, CorpseState.Part part, Team team, UnitConfig resurrecter) {
        if (part.Team != team) return false;
        if (fr.FindConfig<UnitConfig>(part.SourceUnitConfigId) == null) return false;

        var tags = resurrecter.resurrectCorpseTags;
        return tags == null || tags.Length == 0 || part.Tags.HasAny(tags);
    }

    /**
     * Триггеры "при пересечении трупа" с oncePerEntity: юниту нужен труп, которого он ещё не касался.
     * Без oncePerEntity триггер не управляет движением, иначе юнит ходил бы между трупами бесконечно.
     */
    private static void CollectCrossingRuntimes(UnitState unit, UnitConfig config) {
        CrossingRuntimes.Clear();
        AddCrossing(unit, config.abilityConfigs);
        AddCrossing(unit, unit.Abilities.ExtraConfigs);
    }

    private static void AddCrossing(UnitState unit, IReadOnlyList<AbilityConfig> configs) {
        if (configs == null) return;

        for (var i = 0; i < configs.Count; i++) {
            var ability = configs[i];
            if (ability == null || ability.action == null) continue;
            if (ability.trigger is not EventAbilityTrigger trigger) continue;
            if (trigger.eventKind != AbilityEventKind.CorpseCrossed || !trigger.oncePerEntity) continue;
            if (unit.Abilities.IsConfigSuppressed(ability.id)) continue;

            unit.AbilityRuntimes.TryGetValue(ability.id, out var runtime);
            if (runtime != null && trigger.oncePerLife && runtime.Fired) continue;

            // Рантайм ещё не создан - способность ни одного трупа не засчитала
            CrossingRuntimes.Add(runtime ?? EmptyRuntime);
        }
    }

    private static readonly AbilityTriggerRuntime EmptyRuntime = new();

    private static bool WantsToCross(UnitState unit, CorpseState corpse) {
        if (unit.TouchingCorpses.Contains(corpse.Id)) return false;

        for (var i = 0; i < CrossingRuntimes.Count; i++) {
            if (!CrossingRuntimes[i].SeenEntities.Contains(corpse.Id)) return true;
        }

        return false;
    }
}
