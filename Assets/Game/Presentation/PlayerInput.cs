public interface PlayerInput {
    public sealed class UpgradeBase : PlayerInput {
    }

    public sealed class SpecialWeapon : PlayerInput {
    }

    /** Найм юнитов в руку (из казармы). */
    public sealed class HireUnits : PlayerInput {
        public ConfigId UnitConfigId { get; }
        public int Count { get; }

        public HireUnits(ConfigId unitConfigId, int count) {
            UnitConfigId = unitConfigId;
            Count = count;
        }
    }

    /** Выставить карточку юнита из руки на клетку поля. */
    public sealed class PlaceUnit : PlayerInput {
        public ConfigId UnitConfigId { get; }
        public GridCoord Cell { get; }

        public PlaceUnit(ConfigId unitConfigId, GridCoord cell) {
            UnitConfigId = unitConfigId;
            Cell = cell;
        }
    }

    /** Перенести выставленного юнита на другую клетку. */
    public sealed class MoveUnit : PlayerInput {
        public int UnitId { get; }
        public GridCoord Cell { get; }

        public MoveUnit(int unitId, GridCoord cell) {
            UnitId = unitId;
            Cell = cell;
        }
    }

    /** Перенести группу выделенных юнитов (все сразу или никто). */
    public sealed class MoveUnits : PlayerInput {
        public int[] UnitIds { get; }
        public GridCoord[] Cells { get; }

        public MoveUnits(int[] unitIds, GridCoord[] cells) {
            UnitIds = unitIds;
            Cells = cells;
        }
    }

    /** Вернуть выставленного юнита с поля в руку. */
    public sealed class ReturnUnit : PlayerInput {
        public int UnitId { get; }

        public ReturnUnit(int unitId) {
            UnitId = unitId;
        }
    }

    public sealed class BuySlot : PlayerInput {
    }

    /** Лазарет: вылечить всех раненых юнитов за еду. */
    public sealed class HealUnits : PlayerInput {
    }

    public sealed class BuildTurret : PlayerInput {
        public ConfigId TurretConfigId { get; }
        public int SlotIndex { get; }

        public BuildTurret(ConfigId turretConfigId, int slotIndex) {
            TurretConfigId = turretConfigId;
            SlotIndex = slotIndex;
        }
    }

    public sealed class DestroyTurret : PlayerInput {
        public int SlotIndex { get; }

        public DestroyTurret(int slotIndex) {
            SlotIndex = slotIndex;
        }
    }

    /** Постройка/улучшение здания, заказ бонусного здания у архитектора. */
    public sealed class UpgradeBuilding : PlayerInput {
        public ConfigId BuildingId { get; }

        public UpgradeBuilding(ConfigId buildingId) {
            BuildingId = buildingId;
        }
    }

    public sealed class SpecializeBuilding : PlayerInput {
        public ConfigId BuildingId { get; }
        public int Index { get; }

        public SpecializeBuilding(ConfigId buildingId, int index) {
            BuildingId = buildingId;
            Index = index;
        }
    }

    public sealed class SetAutoRebuy : PlayerInput {
        public ConfigId BuildingId { get; }
        public bool Enabled { get; }

        public SetAutoRebuy(ConfigId buildingId, bool enabled) {
            BuildingId = buildingId;
            Enabled = enabled;
        }
    }

    public sealed class StartBattle : PlayerInput {
    }
}
