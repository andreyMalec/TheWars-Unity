using JetBrains.Annotations;
using UnityEngine;

public interface ProjectileEvent : IEvent {
    public int EntityId { get; }

    public interface Hit : ProjectileEvent {
        public struct Unit : Hit {
            public int EntityId { get; }
            public EntityPosition HitPoint { get; }
            [NotNull] public UnitState UnitTarget { get; }

            public Unit(int entityId, EntityPosition hitPoint, [NotNull] UnitState unitTarget) {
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