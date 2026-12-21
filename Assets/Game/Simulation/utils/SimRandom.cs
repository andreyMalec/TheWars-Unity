/**
 * Детерминированный "рандом" симуляции: значение зависит только от тика, id сущности и соли,
 * поэтому одинаково на всех клиентах (в отличие от UnityEngine.Random).
 */
public static class SimRandom {
    public static uint Hash(int tick, int entityId, int salt) {
        unchecked {
            var h = (uint)(entityId * 73856093) ^ (uint)(tick * 19349663) ^ (uint)(salt * 83492791);
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            h *= 2246822519u;
            h ^= h >> 13;
            return h;
        }
    }

    /** Число в диапазоне [0, 1). */
    public static float Value(int tick, int entityId, int salt) {
        return (Hash(tick, entityId, salt) & 0xFFFFFF) / (float)0x1000000;
    }

    /** Целое в диапазоне [0, count). */
    public static int Range(int tick, int entityId, int salt, int count) {
        if (count <= 0) return 0;
        return (int)(Hash(tick, entityId, salt) % (uint)count);
    }

    public static bool Chance(int tick, int entityId, int salt, float chance) {
        if (chance <= 0f) return false;
        if (chance >= 1f) return true;
        return Value(tick, entityId, salt) < chance;
    }
}

/** Соли для разных бросков, чтобы они не коррелировали между собой в одном тике. */
public static class RandomSalt {
    public const int Crit = 1;
    public const int Chaotic = 2;
    public const int Confusion = 3;
    public const int ConfusionTarget = 4;
    public const int Break = 5;
    public const int Inspired = 6;
}
