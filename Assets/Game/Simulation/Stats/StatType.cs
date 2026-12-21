public enum StatType {
    MoveSpeed,
    // Урон одной атаки (база - UnitConfig.damage)
    Damage,
    // Множитель скорости атаки (база 1): тики атаки делятся на это значение
    AttackSpeed,
    // Множитель входящего урона (база 1): Уязвимость (+), Непробиваемый (-)
    DamageTaken,
    // Шанс критического удара 0..1 (база - UnitConfig.critChance)
    CritChance,
}

public enum StatModifierMode {
    Flat,
    AdditivePercent,
    MultiplicativePercent,
}

public enum StatModifierSource {
    Status,
    Buff,
    Equipment,
    // Пассивные способности (Легионер и т.п.), пересчитываются каждый тик
    Ability,
    // Здания базы (казармы, бонусные здания)
    Building,
}

public readonly struct StatModifier {
    public readonly StatType Stat;
    public readonly StatModifierMode Mode;
    public readonly float Value;
    public readonly StatModifierSource Source;

    public StatModifier(StatType stat, StatModifierMode mode, float value, StatModifierSource source) {
        Stat = stat;
        Mode = mode;
        Value = value;
        Source = source;
    }
}
