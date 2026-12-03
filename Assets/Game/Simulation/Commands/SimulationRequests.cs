
public struct SpawnUnitRequest {
    public Team Team;
    public ConfigId UnitConfigId;
    public EntityType EntityType;
}

public struct BuildTurretRequest {
    public Team Team;
    public ConfigId TurretConfigId;
    public TurretSlot Slot;
}

public struct DestroyTurretRequest {
    public Team Team;
    public TurretSlot Slot;
}

public struct BuySlotRequest {
    public Team Team;
}

public struct UpgradeBaseRequest {
    public Team Team;
}

public struct SpecialWeaponRequest {
    public Team Team;
}

public enum DamageSource {
    Melee,
    Projectile,
    Instant,
}

public struct DamageRequest {
    public int SourceEntityId;
    public int TargetEntityId;
    public int Amount;
    public DamageSource Source;
}

public struct StatusRequest {
    public int SourceEntityId;
    public int TargetEntityId;
    public StatusEffectSpec Spec;
}