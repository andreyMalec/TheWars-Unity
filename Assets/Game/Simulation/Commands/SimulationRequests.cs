
using UnityEngine;

public struct SpawnUnitRequest {
    public Team Team;
    public ConfigId UnitConfigId;
    public EntityType EntityType;
    // Задел на будущий ручной выбор клетки на своей половине карты.
    // Пока HasSpawnCell == false, спавн идёт в случайную свободную клетку домашнего ряда.
    public bool HasSpawnCell;
    public GridCoord SpawnCell;
}

public struct BuildTurretRequest {
    public Team Team;
    public ConfigId TurretConfigId;
    public TurretSlot Slot;
}

public struct DestroyTurretRequest {
    public Team Team;
    public TurretSlot Slot;
}

public struct BuySlotRequest {
    public Team Team;
}

public struct UpgradeBaseRequest {
    public Team Team;
}

public struct SpecialWeaponRequest {
    public Team Team;
}

public enum DamageSource {
    Melee,
    Projectile,
    Spell,
    Instant,
}

public struct DamageRequest {
    public int SourceEntityId;
    public int TargetEntityId;
    public int Amount;
    public DamageSource Source;
    // Точка попадания (для VFX); 0 для мгновенного урона
    public EntityPosition HitPoint;
    // 0 для ближнего боя и мгновенного урона
    public int ProjectileId;
    public StatusOnHit[] OnHit;
    // Кого может затронуть урон относительно команды источника
    public AffectSide Side;
}

public struct StatusRequest {
    public int SourceEntityId;
    public int TargetEntityId;
    public StatusEffectSpec Spec;
}

public struct SpellSpawnRequest {
    public Team Team;
    public ConfigId SpellConfigId;
    public EntityPosition Position;
    public Vector2 Direction;
    public int SourceEntityId;
    public int InitialTargetEntityId;
}

public struct CorpseSpawnRequest {
    public Team Team;
    public EntityPosition Position;
    // Вес трупа: 1 для обычного юнита, больше для крупного
    public int Weight;
    public ConfigId SourceUnitConfigId;
    // Теги трупа (Свежий, Механический...): определяются по тегам погибшего юнита
    public CorpseTag[] Tags;
}