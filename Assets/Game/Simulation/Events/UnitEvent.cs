using UnityEngine;

public enum HitNegateReason {
    None,
    Shield,
    Evade,
    Parry,
    Flying,
}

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
        public EntityPosition HitPoint { get; }

        public DamageTaken(int entityId, EntityPosition hitPoint) {
            EntityId = entityId;
            HitPoint = hitPoint;
        }
    }

    public struct HitNegated : UnitEvent {
        public int EntityId { get; }
        public HitNegateReason Reason { get; }

        public HitNegated(int entityId, HitNegateReason reason) {
            EntityId = entityId;
            Reason = reason;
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