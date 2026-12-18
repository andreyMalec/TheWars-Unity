using UnityEngine;

public interface SpellEvent : IEvent {
    public int EntityId { get; }

    public struct Exploded : SpellEvent {
        public int EntityId { get; }
        public EntityPosition Position { get; }
        public float Radius { get; }

        public Exploded(int entityId, EntityPosition position, float radius) {
            EntityId = entityId;
            Position = position;
            Radius = radius;
        }
    }
}
