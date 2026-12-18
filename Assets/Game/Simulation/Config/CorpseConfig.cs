using System;
using UnityEngine;

public enum CorpsePileTier {
    Small = 0,
    Big = 1,
    Mountain = 2,
}

[Serializable]
public struct CorpseTagMapping {
    [Tooltip("Тег погибшего юнита (Живое, Механическое...)")]
    public UnitTag unitTag;

    [Tooltip("Теги, которые получает его труп (например, Живое -> Свежий)")]
    public CorpseTag[] corpseTags;
}

[CreateAssetMenu(menuName = "Game/Config/Corpse Config")]
public sealed class CorpseConfig : ScriptableObject, EntityConfig {
    public ConfigId id { get; private set; }

    [Header("Merging")]
    [Tooltip("Радиус, в котором новые трупы сливаются в одну кучу")]
    public float mergeRadius = 0.6f;

    [Tooltip("Тег крупного юнита: его труп считается за bigUnitWeight частей")]
    public UnitTag bigTag;

    [Tooltip("Сколько частей весит труп крупного юнита")]
    public int bigUnitWeight = 2;

    [Header("Piles")]
    [Tooltip("Со скольких частей куча становится большой")]
    public int bigPileParts = 2;

    [Tooltip("Со скольких частей куча становится горой; гора блокирует проход")]
    public int mountainPileParts = 4;

    public float smallRadius = 0.45f;
    public float bigRadius = 0.7f;
    public float mountainRadius = 1.1f;

    [Tooltip("Здоровье кучи за каждую часть; гора должна быть сломана, чтобы пройти")]
    public int healthPerPart = 30;

    [Header("Corpse Tags")]
    [Tooltip("Теги трупа по тегам погибшего юнита: Живое -> Свежий, Механическое -> Механический...")]
    public CorpseTagMapping[] unitTagMappings;

    [Tooltip("Теги трупа, если ни один тег юнита не подошёл")]
    public CorpseTag[] defaultCorpseTags;

    [Header("Presentation")]
    public GameObject smallPrefab;
    public GameObject bigPrefab;
    public GameObject mountainPrefab;

    public CorpsePileTier TierFor(int parts) {
        if (parts >= mountainPileParts) return CorpsePileTier.Mountain;
        if (parts >= bigPileParts) return CorpsePileTier.Big;
        return CorpsePileTier.Small;
    }

    public float RadiusFor(CorpsePileTier tier) {
        switch (tier) {
            case CorpsePileTier.Mountain:
                return Mathf.Max(0f, mountainRadius);
            case CorpsePileTier.Big:
                return Mathf.Max(0f, bigRadius);
            default:
                return Mathf.Max(0f, smallRadius);
        }
    }

    public int HealthFor(int parts) {
        return Mathf.Max(1, parts) * Mathf.Max(1, healthPerPart);
    }

    /**
     * Теги трупа по тегам погибшего юнита: Живое -> Свежий, Механическое -> Механический.
     */
    public CorpseTag[] TagsFor(UnitTag[] unitTags) {
        CorpseTag[] result = null;
        var matched = false;

        if (unitTagMappings != null) {
            for (var i = 0; i < unitTagMappings.Length; i++) {
                var mapping = unitTagMappings[i];
                if (mapping.unitTag == null) continue;
                if (!UnitTagSetContains(unitTags, mapping.unitTag)) continue;

                matched = true;
                if (mapping.corpseTags == null || mapping.corpseTags.Length == 0) continue;

                var oldLength = result != null ? result.Length : 0;
                var merged = new CorpseTag[oldLength + mapping.corpseTags.Length];
                if (result != null) {
                    Array.Copy(result, merged, oldLength);
                }

                Array.Copy(mapping.corpseTags, 0, merged, oldLength, mapping.corpseTags.Length);
                result = merged;
            }
        }

        if (!matched) {
            return defaultCorpseTags;
        }

        return result ?? defaultCorpseTags;
    }

    private static bool UnitTagSetContains(UnitTag[] unitTags, UnitTag tag) {
        if (unitTags == null || tag == null) return false;

        for (var i = 0; i < unitTags.Length; i++) {
            if (unitTags[i] == tag) return true;
        }

        return false;
    }

    public GameObject PrefabFor(CorpsePileTier tier) {        switch (tier) {
            case CorpsePileTier.Mountain:
                return mountainPrefab != null ? mountainPrefab : bigPrefab;
            case CorpsePileTier.Big:
                return bigPrefab != null ? bigPrefab : smallPrefab;
            default:
                return smallPrefab;
        }
    }

    private void OnValidate() {
        id = ConfigId.ForObject(this);

        mergeRadius = Mathf.Max(0f, mergeRadius);
        bigUnitWeight = Mathf.Max(1, bigUnitWeight);
        bigPileParts = Mathf.Max(1, bigPileParts);
        mountainPileParts = Mathf.Max(bigPileParts, mountainPileParts);
        smallRadius = Mathf.Max(0f, smallRadius);
        bigRadius = Mathf.Max(0f, bigRadius);
        mountainRadius = Mathf.Max(0f, mountainRadius);
        healthPerPart = Mathf.Max(1, healthPerPart);
    }
}
