public interface PlayerInput {
    public sealed class UpgradeBase : PlayerInput {
    }

    public sealed class SpecialWeapon : PlayerInput {
    }

    /** Покупка юнита в руку (индекс кнопки = EntityType в текущей эпохе). */
    public sealed class BuyUnit : PlayerInput {
        public int UnitIndex { get; }

        public BuyUnit(int unitIndex) {
            UnitIndex = unitIndex;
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

    public sealed class BuySlot : PlayerInput {
    }

    public sealed class BuildTurret : PlayerInput {
        public int TurretIndex { get; }
        public int SlotIndex { get; }

        public BuildTurret(int turretIndex, int slotIndex) {
            TurretIndex = turretIndex;
            SlotIndex = slotIndex;
        }
    }

    public sealed class DestroyTurret : PlayerInput {
        public int SlotIndex { get; }

        public DestroyTurret(int slotIndex) {
            SlotIndex = slotIndex;
        }
    }

    public sealed class StartBattle : PlayerInput {
    }
}