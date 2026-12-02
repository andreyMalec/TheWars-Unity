public enum StatType {
    MoveSpeed,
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
