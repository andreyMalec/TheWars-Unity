using UnityEngine;

public interface UnitEvent : IEvent {
    public int EntityId { get; }

    public struct AttackStarted : UnitEvent {
        public int EntityId { get; }
        public AttackType AttackType { get; }

        public AttackStarted(int entityId, AttackType attackType) {
            EntityId = entityId;
            AttackType = attackType;
        }
    }

    public struct DamageTaken : UnitEvent {
        public int EntityId { get; }
        public Vector2 HitPoint { get; }

        public DamageTaken(int entityId, Vector2 hitPoint) {
            EntityId = entityId;
            HitPoint = hitPoint;
        }
    }

    public struct DeathStarted : UnitEvent {
        public int EntityId { get; }

        public DeathStarted(int entityId) {
            EntityId = entityId;
        }
    }

    public struct StatusApplied : UnitEvent {
        public int EntityId { get; }
        public StatusEffectType StatusType { get; }
        public ConfigId StatusConfigId { get; }

        public StatusApplied(int entityId, StatusEffectType statusType, ConfigId statusConfigId) {
            EntityId = entityId;
            StatusType = statusType;
            StatusConfigId = statusConfigId;
        }
    }

    public struct StatusRemoved : UnitEvent {
        public int EntityId { get; }
        public StatusEffectType StatusType { get; }
        public ConfigId StatusConfigId { get; }

        public StatusRemoved(int entityId, StatusEffectType statusType, ConfigId statusConfigId) {
            EntityId = entityId;
            StatusType = statusType;
            StatusConfigId = statusConfigId;
        }
    }
}