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
        // Кто нанёс урон (юнит/турель/база), 0 - неизвестно
        public int SourceEntityId { get; }

        public DamageTaken(int entityId, EntityPosition hitPoint, int sourceEntityId = 0) {
            EntityId = entityId;
            HitPoint = hitPoint;
            SourceEntityId = sourceEntityId;
        }
    }

    /** Юнит завершил атаку (ударил в ближнем бою или выпустил снаряд). */
    public struct AttackExecuted : UnitEvent {
        public int EntityId { get; }
        public int TargetEntityId { get; }
        public bool IsCrit { get; }

        public AttackExecuted(int entityId, int targetEntityId, bool isCrit) {
            EntityId = entityId;
            TargetEntityId = targetEntityId;
            IsCrit = isCrit;
        }
    }

    /** Юнит погиб. Team - исходная команда (без учёта очарования), KillerEntityId - последний источник урона. */
    public struct Died : UnitEvent {
        public int EntityId { get; }
        public Team Team { get; }
        public int KillerEntityId { get; }

        public Died(int entityId, Team team, int killerEntityId) {
            EntityId = entityId;
            Team = team;
            KillerEntityId = killerEntityId;
        }
    }

    /** Юнит появился посреди боя (воскрешение). */
    public struct Spawned : UnitEvent {
        public int EntityId { get; }

        public Spawned(int entityId) {
            EntityId = entityId;
        }
    }

    /** Юнит вошёл в кучу трупов. */
    public struct CorpseCrossed : UnitEvent {
        public int EntityId { get; }
        public int CorpseEntityId { get; }

        public CorpseCrossed(int entityId, int corpseEntityId) {
            EntityId = entityId;
            CorpseEntityId = corpseEntityId;
        }
    }

    /** Юнит использовал труп (поглотил или воскресил). */
    public struct CorpseConsumed : UnitEvent {
        public int EntityId { get; }
        public int CorpseEntityId { get; }

        public CorpseConsumed(int entityId, int corpseEntityId) {
            EntityId = entityId;
            CorpseEntityId = corpseEntityId;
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