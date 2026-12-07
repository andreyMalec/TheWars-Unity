using UnityEngine;

public interface SpellEvent : IEvent {
    public int EntityId { get; }

    public struct Exploded : SpellEvent {
        public int EntityId { get; }
        public Vector2 Position { get; }
        public float Radius { get; }

        public Exploded(int entityId, Vector2 position, float radius) {
            EntityId = entityId;
            Position = position;
            Radius = radius;
        }
    }
}
