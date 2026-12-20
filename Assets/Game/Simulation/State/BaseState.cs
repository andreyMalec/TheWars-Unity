using UnityEngine;

public class Slot {
    public TurretSlot Type;
    public bool IsActive;
    public bool HasTurret;
    public int TurretId;
    public ConfigId TurretConfigId;
}

public sealed class BaseState : Damageable {
    public int Id { get; set; }
    public ConfigId ConfigId { get; set; }
    public Team Team { get; set; }
    public int Health { get; set; }
    // Здоровье базы на момент начала текущего боя (для досрочного завершения боя)
    public int BattleStartHealth { get; set; }
    public int MaxHealth { get; set; }
    public Epoch Epoch { get; set; }
    public int ResourcesCollected { get; set; }
    public int ResourcesToUpgrade { get; set; }
    public int Resources { get; set; }
    public EntityPosition Position { get; set; }
    public Slot[] Slots { get; set; }
    // Купленные, но ещё не выставленные юниты
    public UnitHand Hand { get; } = new();

    public int NextSlotCost(BaseConfig config, out int index) {
        for (var i = 0; i < Slots.Length; i++) {
            if (!Slots[i].IsActive) {
                index = i;
                return config.slotCost[(TurretSlot)i];
            }
        }

        index = -1;
        return 0;
    }
}