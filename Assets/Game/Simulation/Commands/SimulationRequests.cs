
using UnityEngine;

public struct BuyUnitRequest {
    public Team Team;
    public ConfigId UnitConfigId;
    // Сколько купить (<= 0 — один); покупается, пока хватает ресурсов
    public int Count;
}

public enum BuildingAction {
    // Постройка (T0) или улучшение до следующего тира
    Upgrade,
    // Выбор специализации (последний тир); Value — индекс
    Specialize,
    // Автодокупка погибших; Value — 0/1
    AutoRebuy,
    // Лазарет: вылечить всех раненых на поле
    Heal,
}

public struct BuildingRequest {
    public Team Team;
    public ConfigId BuildingConfigId;
    public BuildingAction Action;
    public int Value;
}

/** Выставить юнита из руки на поле. */
public struct SpawnUnitRequest {
    public Team Team;
    public ConfigId UnitConfigId;
    // Клетка, выбранная игроком; при HasSpawnCell == false берётся случайная свободная клетка своей половины
    public bool HasSpawnCell;
    public GridCoord SpawnCell;
}

/** Вернуть выставленного юнита с поля в руку (фаза закупки). */
public struct ReturnUnitRequest {
    public Team Team;
    public int UnitId;
}

public struct MoveUnitRequest {
    public Team Team;
    public int UnitId;
    public GridCoord Cell;
}

/** Перестановка группы юнитов: все сразу или никто (клетки внутри группы можно занимать друг у друга). */
public struct MoveGroupRequest {
    public Team Team;
    public int[] UnitIds;
    public GridCoord[] Cells;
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

public struct StartBattleRequest {
    public Team Team;
}

public enum DamageSource {
    Melee,
    Projectile,
    Spell,
    Instant,
    // Обратный урон (Шипастый): не порождает повторного отражения и on-hit эффектов
    Reflect,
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
    // Не может быть отменён уклонением/парированием (Засада)
    public bool Unavoidable;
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