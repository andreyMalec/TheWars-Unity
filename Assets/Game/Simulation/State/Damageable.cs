using UnityEngine;

public interface Damageable {
    public int Id { get; }
    public ConfigId ConfigId { get; }
    public Team Team { get; }
    public int Health { get; }
    public int MaxHealth { get; }
    public EntityPosition Position { get; }
}