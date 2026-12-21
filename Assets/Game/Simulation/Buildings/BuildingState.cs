/** Состояние здания на базе. Tier -1 — место пустое (не построено). */
public sealed class BuildingState {
    // Пустое состояние для чтения из представления (никогда не изменяется)
    public static readonly BuildingState Empty = new();

    public ConfigId ConfigId;
    public int Tier = -1;
    // Индекс выбранной специализации (T3), -1 — не выбрана
    public int Specialization = -1;
    // Для казарм: после боя автоматически докупать погибших юнитов
    public bool AutoRebuy;

    public bool IsBuilt => Tier >= 0;
    public bool IsSpecialized => Specialization >= 0;

    /** Тир для отображения: T0..T2, специализация — следующий за последним. */
    public int DisplayTier(BuildingConfig config) {
        return IsSpecialized ? config.SpecializationTier : Tier;
    }
}

/** Юнит, погибший в бою: кандидат на автоматическую докупку. */
public struct LostUnit {
    public int UnitId;
    public ConfigId UnitConfigId;
    public EntityType UnitType;
    public GridCoord HomeCell;
}
