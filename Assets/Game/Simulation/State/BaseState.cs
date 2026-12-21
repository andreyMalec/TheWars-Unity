using System.Collections.Generic;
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
    // Склад всех ресурсов; Resources — еда (базовый ресурс, им платят доход, награды и слоты)
    public ResourceBank Bank { get; } = new();
    public int Resources {
        get => Bank[ResourceType.Food];
        set => Bank[ResourceType.Food] = value;
    }
    public EntityPosition Position { get; set; }
    public Slot[] Slots { get; set; }
    // Купленные, но ещё не выставленные юниты
    public UnitHand Hand { get; } = new();
    // Здания базы по id конфига; запись создаётся при первой постройке
    public Dictionary<ConfigId, BuildingState> Buildings { get; } = new();
    // Увеличивается при любом изменении зданий (для перерисовки представления)
    public int BuildingsVersion { get; set; }
    // Юниты, погибшие в текущем бою (для автоматической докупки)
    public List<LostUnit> LostUnits { get; } = new();

    public BuildingState FindBuilding(ConfigId id) {
        return Buildings.TryGetValue(id, out var state) ? state : null;
    }

    public BuildingState GetOrCreateBuilding(ConfigId id) {
        if (!Buildings.TryGetValue(id, out var state)) {
            state = new BuildingState { ConfigId = id };
            Buildings[id] = state;
        }

        return state;
    }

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