using UnityEngine;

public sealed class SpellState {
    public int Id;
    public ConfigId ConfigId;
    public Team Team;
    public int SourceEntityId;
    public int InitialTargetEntityId;
    public EntityPosition Position;
    public Vector2 Direction;
    public Vector2 CasterOffset;
    public float Speed;
    public float Radius;
    public float Scale = 1f;
    public int SpawnTick;
    public int ExpireTick;
    public int NextDamageTick;
    public int NextStatusTick;
    public int NextHealTick;
}
