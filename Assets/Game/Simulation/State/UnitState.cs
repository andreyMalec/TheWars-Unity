using System.Collections.Generic;
using UnityEngine;

public enum UnitDirection {
    Left = -1,
    Right = 1
}

public sealed class UnitState : Damageable {
    public int Id { get; set; }
    public Team Team { get; set; }
    public ConfigId ConfigId { get; set; }
    public EntityPosition Position { get; set; }
    // Клетка, на которую юнит выставлен в фазе закупки; после боя он возвращается сюда
    public GridCoord HomeCell;
    public bool IsMoving;
    public bool IsAlive;
    public int DeathTick;
    public UnitDirection Direction { get; set; }
    public int Health { get; set; }
    public int MaxHealth { get; set; }
    public int TargetEntityId { get; set; }
    public EntityPosition LastTargetPosition;
    public AttackState Attack;
    public StatSheet Stats { get; } = new();
    public StatusEffectSet Statuses { get; }
    public AbilityState Abilities { get; } = new();
    public UnitTagSet Tags { get; } = new();

    // Charm подменяет команду юнита; здесь хранится исходная для восстановления
    public bool CharmedByStatus;
    public Team CharmOriginalTeam;
    // После окончания Fear/Charm юнит должен разойтись с другими юнитами
    public bool NeedsSeparation;
    public bool WasFeared;

    // Гора трупов, перекрывающая путь: юнит атакует её, пока не сломает
    public int BlockedCorpseId;

    // Рантайм-состояние триггеров способностей, ключ - id конфига способности
    public Dictionary<ConfigId, AbilityTriggerRuntime> AbilityRuntimes { get; } = new();

    public UnitState() {
        Statuses = new StatusEffectSet(Stats);
    }
}

public struct AttackState {
    public int RecoveryTick;
    public int ExecuteTick;
    public AttackType AttackType;
    public int AttackIndex;

    public bool IsAttacking(Frame fr) {
        return ExecuteTick > 0 || RecoveryTick > fr.Tick;
    }
}

public sealed class AbilityState {
    public UnitAbility Flags;
    public int ShieldHits;
    public int EvadeCharges;
    public int InvisibleUntilTick;
    public int ParryReadyTick;

    public void Init(UnitConfig config, int tick) {
        Flags = config.abilities;

        ShieldHits = Has(UnitAbility.Shielded) ? config.shieldHits : 0;
        EvadeCharges = Has(UnitAbility.Evasive) ? config.evadeCharges : 0;
        InvisibleUntilTick = Has(UnitAbility.Invisible)
            ? tick + Mathf.RoundToInt(config.invisibleDuration * Simulation.TickRate)
            : 0;
        ParryReadyTick = Has(UnitAbility.Parry) ? tick : 0;
    }

    public bool Has(UnitAbility ability) {
        return (Flags & ability) != 0;
    }

    public bool IsInvisible(int tick) {
        return Has(UnitAbility.Invisible) && InvisibleUntilTick > tick;
    }

    public bool IsFlying => Has(UnitAbility.Flying);
}