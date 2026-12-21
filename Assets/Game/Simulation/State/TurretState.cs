using UnityEngine;

public enum TurretSlot {
    Slot1,
    Slot2,
    Slot3,
    Slot4,
}

public sealed class TurretState {
    public int Id;
    public Team Team;
    public ConfigId ConfigId;
    public TurretSlot Slot;
    public EntityPosition Position;
    public float Rotation;
    public int TargetEntityId;
    public EntityPosition LastTargetPosition;
    public int RecoveryTick;
    public int ExecuteTick;
    public int AttackIndex;
    // Бонусы зданий базы (мастерская башен, бонусные здания)
    public float DamageMultiplier = 1f;
    public float RangeMultiplier = 1f;
    // Множитель скорости атаки: тики атаки делятся на него, анимация ускоряется
    public float AttackSpeedMultiplier = 1f;
}