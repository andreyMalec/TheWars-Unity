using System.Collections.Generic;
using UnityEngine;

public sealed class ProjectileState {
    public int Id;
    public ConfigId ConfigId;
    public Team Team;
    public int SourceEntityId;
    public int TargetEntityId;
    public float Damage;
    // Засада: попадание нельзя отменить уклонением/парированием
    public bool Unavoidable;
    public EntityPosition Position;

    // Высота над полем боя (третья координата Position); для Ballistic меняется под гравитацией
    public float Height {
        get => Position.height;
        set => Position.height = value;
    }
    // Вертикальная скорость снаряда (Ballistic)
    public float VerticalVelocity;
    public Vector2 Velocity;
    public Vector2 Direction;
    public float Speed;
    public float Lifetime = 10f;
    public ProjectileType Type = ProjectileType.Linear;

    // Piercing
    public int HitsRemaining;
    public readonly HashSet<int> HitTargets = new();

    // Boomerang
    public float Travelled;
    public bool Returning;
}