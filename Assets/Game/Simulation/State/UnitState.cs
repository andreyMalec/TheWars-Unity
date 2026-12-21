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

    // Последний нанёсший урон (для атрибуции убийства: Вдохновлённый, триггер "убил врага")
    public int LastDamageSourceId;
    // Цель на прошлом тике (для триггера "при смене цели")
    public int TrackedTargetId;
    // Трупы, через которые юнит проходит сейчас (для "при пересечении трупа")
    public readonly HashSet<int> TouchingCorpses = new();
    // Воскрешён посреди боя без свободной клетки или призван: удаляется после боя
    public bool Temporary;
    // Кто призвал (0 — не призванный). Призванные не дают награды и не оставляют трупов
    public int SummonerId;
    public bool IsSummoned => SummonerId != 0;

    // Отбрасывание: смещение за тик и сколько тиков осталось (в это время юнит не ходит сам)
    public Vector2 KnockbackVelocity;
    public int KnockbackTicks;

    // Charm подменяет команду юнита; здесь хранится исходная для восстановления
    public bool CharmedByStatus;
    public Team CharmOriginalTeam;
    // После окончания Fear/Charm юнит должен разойтись с другими юнитами
    public bool NeedsSeparation;
    public bool WasFeared;

    // Гора трупов, перекрывающая путь: юнит атакует её, пока не сломает
    public int BlockedCorpseId;

    // Труп, к которому юнит идёт ради способности (поглощение, воскрешение, пересечение); его не атакуют
    public int InteractionCorpseId;

    // Рантайм-состояние триггеров способностей, ключ - id конфига способности
    public Dictionary<ConfigId, AbilityTriggerRuntime> AbilityRuntimes { get; } = new();

    public UnitState() {
        Statuses = new StatusEffectSet(Stats, Abilities);
    }
}

public struct AttackState {
    public int RecoveryTick;
    public int ExecuteTick;
    public AttackType AttackType;
    public int AttackIndex;
    // Замешательство: эта атака направлена в случайного врага вместо цели
    public int OverrideTargetId;
    // Цель на момент начала атаки: удар уходит в неё, даже если юнит уже сменил цель (например, на труп)
    public int TargetEntityId;

    public bool IsAttacking(Frame fr) {
        return ExecuteTick > 0 || RecoveryTick > fr.Tick;
    }
}

public sealed class AbilityState {
    public UnitAbility Flags;
    // Способности, отключённые статусом Break
    public UnitAbility Suppressed;
    public readonly List<ConfigId> SuppressedConfigs = new();

    public int ShieldHits;
    public int EvadeCharges;
    public int InvisibleUntilTick;
    public int ParryReadyTick;

    public bool AmbushUsed;
    public float HeavyHitterBonus;
    public int CarapaceHitCount;
    public int CorpseEatReadyTick;
    public int ResurrectReadyTick;
    // Легионер: сколько союзников-легионеров учтено (для лога изменений)
    public int LegionAllies;

    // Предсмертный удар: юнит получил смертельный урон и живёт до своей атаки
    public bool DyingStrikeUsed;
    public bool DyingStrikeActive;
    public int DyingStrikeDeadlineTick;

    // Вдохновлённый: конфиг-источник параметров для украденных способностей
    private readonly Dictionary<UnitAbility, UnitConfig> _paramSources = new();
    // Вдохновлённый: украденные способности-триггеры
    public readonly List<AbilityConfig> ExtraConfigs = new();

    public void Init(UnitConfig config, int tick) {
        Flags = config.abilities;
        _paramSources.Clear();
        ExtraConfigs.Clear();

        ShieldHits = 0;
        EvadeCharges = 0;
        InvisibleUntilTick = 0;
        ParryReadyTick = 0;
        InitCharges(Flags, config, tick);

        AmbushUsed = false;
        HeavyHitterBonus = 0f;
        LegionAllies = 0;
        CarapaceHitCount = 0;
        CorpseEatReadyTick = tick;
        ResurrectReadyTick = tick;
        DyingStrikeUsed = false;
        DyingStrikeActive = false;
        DyingStrikeDeadlineTick = 0;
    }

    /** Добавляет способность во время боя (Вдохновлённый); параметры берутся из конфига-источника. */
    public void Grant(UnitAbility ability, UnitConfig source, int tick) {
        if ((Flags & ability) != 0) return;
        Flags |= ability;
        _paramSources[ability] = source;
        InitCharges(ability, source, tick);
    }

    private void InitCharges(UnitAbility abilities, UnitConfig config, int tick) {
        if ((abilities & UnitAbility.Shielded) != 0) ShieldHits = config.shieldHits;
        if ((abilities & UnitAbility.Evasive) != 0) EvadeCharges = config.evadeCharges;
        if ((abilities & UnitAbility.Invisible) != 0) {
            InvisibleUntilTick = tick + Mathf.RoundToInt(config.invisibleDuration * Simulation.TickRate);
        }

        if ((abilities & UnitAbility.Parry) != 0) ParryReadyTick = tick;
    }

    /** Конфиг, из которого брать параметры способности: украденной - у жертвы, иначе свой. */
    public UnitConfig ParamsFor(UnitAbility ability, UnitConfig own) {
        return _paramSources.TryGetValue(ability, out var source) && source != null ? source : own;
    }

    public bool Has(UnitAbility ability) {
        return (Flags & ~Suppressed & ability) != 0;
    }

    public bool IsConfigSuppressed(ConfigId id) {
        return SuppressedConfigs.Contains(id);
    }

    public bool IsInvisible(int tick) {
        return Has(UnitAbility.Invisible) && InvisibleUntilTick > tick;
    }

    public bool IsFlying => Has(UnitAbility.Flying);
}
