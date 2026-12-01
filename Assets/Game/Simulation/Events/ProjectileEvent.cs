using JetBrains.Annotations;
using UnityEngine;

public interface ProjectileEvent : IEvent {
    public int EntityId { get; }

    public interface Hit : ProjectileEvent {
        public struct Unit : Hit {
            public int EntityId { get; }
            public Vector2 HitPoint { get; }
            [NotNull] public UnitState UnitTarget { get; }

            public Unit(int entityId, Vector2 hitPoint, [NotNull] UnitState unitTarget) {
                EntityId = entityId;
                HitPoint = hitPoint;
                UnitTarget = unitTarget;
            }
        }

        public struct Ground : Hit {
            public int EntityId { get; }

            public Ground(int entityId) {
                EntityId = entityId;
            }
        }
    }
}