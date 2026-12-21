using System;
using UnityEngine;

public static class CorpseUtility {
    public static float Radius(Frame fr, CorpseState corpse) {
        var config = fr.FindConfig<CorpseConfig>(corpse.ConfigId);
        return config != null ? config.RadiusFor(corpse.Tier) : 1f;
    }

    /**
     * Ближайшая куча, в которой есть подходящий труп, на расстоянии range от края кучи.
     */
    public static bool TryFindNearest(
        Frame fr, Vector2 origin, float range, Func<CorpseState.Part, bool> match, out CorpseState best
    ) {
        best = null;
        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Corpses) {
            var corpse = pair.Value;
            if (corpse.Health <= 0 || !corpse.HasParts) continue;
            if (!HasPart(corpse, match)) continue;

            var reach = Mathf.Max(0f, range) + Radius(fr, corpse);
            var distanceSqr = corpse.Position.FlatSqrDistanceTo(origin);
            if (distanceSqr > reach * reach || distanceSqr >= bestDistanceSqr) continue;

            best = corpse;
            bestDistanceSqr = distanceSqr;
        }

        return best != null;
    }

    public static bool HasPart(CorpseState corpse, Func<CorpseState.Part, bool> match) {
        for (var i = 0; i < corpse.Members.Count; i++) {
            if (match == null || match(corpse.Members[i])) return true;
        }

        return false;
    }

    /**
     * Забирает один подходящий труп из кучи (поглощение/воскрешение) и пересчитывает размер,
     * здоровье и теги кучи. Пустая куча получает Health = 0 и будет убрана CorpseSystem.
     */
    public static bool TakePart(
        Frame fr, CorpseState corpse, Func<CorpseState.Part, bool> match, out CorpseState.Part part
    ) {
        part = null;

        for (var i = 0; i < corpse.Members.Count; i++) {
            if (match != null && !match(corpse.Members[i])) continue;

            part = corpse.Members[i];
            corpse.Members.RemoveAt(i);
            corpse.Parts = Mathf.Max(0, corpse.Parts - part.Weight);
            break;
        }

        if (part == null) return false;

        corpse.RecalcTags();

        if (!corpse.HasParts) {
            corpse.Health = 0;
            return true;
        }

        var config = fr.FindConfig<CorpseConfig>(corpse.ConfigId);
        if (config != null) {
            corpse.Tier = config.TierFor(corpse.Parts);
            corpse.MaxHealth = config.HealthFor(corpse.Parts);
            corpse.Health = Mathf.Min(corpse.Health, corpse.MaxHealth);
        }

        return true;
    }
}
