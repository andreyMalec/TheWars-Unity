public sealed class ActiveStatus {
    public StatusEffectSpec Spec;
    public int Stacks = 1;
    public int ExpireTick;
    public int NextTickTick;
    public int AppliedTick;
    public int SourceEntityId;

    // Break: что именно отключено (выбирается при наложении)
    public UnitAbility BrokenAbility;
    public ConfigId BrokenAbilityConfig;
}
