using System.Collections.Generic;
using UnityEngine;

/**
 * Per-unit, per-trigger runtime state. Owned by AbilityState, created lazily by AbilitySystem.
 */
public sealed class AbilityTriggerRuntime {
    public bool Initialized;
    public bool Fired;
    public int LastFireTick;
    public int NextTick;
    public int HitCount;
    public EntityPosition LastPosition;
    public float Distance;

    // Сущность, из-за которой сработал триггер (атакующий, труп, погибший союзник...)
    public int EventEntityId;
    // Сущности, уже засчитанные триггером ("один раз на труп/цель")
    public readonly HashSet<int> SeenEntities = new();
    // Сущности, находящиеся рядом (триггер близости)
    public readonly HashSet<int> Inside = new();
    // Состояние условия на прошлой проверке (триггер условия)
    public bool ConditionWasTrue;
    // Цели, на которые действие уже применялось ("один раз на цель")
    public readonly HashSet<int> ActionTargets = new();
}

/** События способностей относительно юнита-владельца триггера. */
public enum AbilityEventKind {
    // Получил удар (Other - атакующий)
    DamageTaken,
    // Совершил атаку (Other - цель)
    AttackLanded,
    // Сменил цель (Other - новая цель)
    TargetChanged,
    // Погиб союзник (Other - союзник)
    AllyDied,
    // Погиб враг
    EnemyDied,
    // Погиб любой юнит - появился труп
    AnyDied,
    // Убил врага (Other - жертва)
    KilledEnemy,
    // Прошёл через кучу трупов (Other - куча)
    CorpseCrossed,
    // Использовал труп: поглотил или воскресил (Other - куча)
    CorpseConsumed,
    // На поле появился враг (воскрешение и т.п.)
    EnemyAppeared,
    // На поле появился союзник
    AllyAppeared,
    // Начался бой (одно событие в первом тике боя)
    BattleStarted,
}

public readonly struct AbilityEvent {
    public readonly AbilityEventKind Kind;
    public readonly int OtherEntityId;

    public AbilityEvent(AbilityEventKind kind, int otherEntityId) {
        Kind = kind;
        OtherEntityId = otherEntityId;
    }
}

public readonly struct AbilityTriggerContext {
    public readonly Simulation Simulation;
    public readonly Frame Frame;
    public readonly UnitState Unit;
    public readonly AbilityTriggerRuntime Runtime;
    // Юнит получил урон в этом тике
    public readonly bool HitThisTick;
    // События этого тика, касающиеся юнита
    public readonly IReadOnlyList<AbilityEvent> Events;

    public AbilityTriggerContext(
        Simulation simulation,
        Frame frame,
        UnitState unit,
        AbilityTriggerRuntime runtime,
        bool hitThisTick,
        IReadOnlyList<AbilityEvent> events
    ) {
        Simulation = simulation;
        Frame = frame;
        Unit = unit;
        Runtime = runtime;
        HitThisTick = hitThisTick;
        Events = events;
    }

    public int CountEvents(AbilityEventKind kind) {
        if (Events == null) return 0;
        var count = 0;
        for (var i = 0; i < Events.Count; i++) {
            if (Events[i].Kind == kind) count++;
        }

        return count;
    }
}

/**
 * Strategy for when a unit ability fires. Config assets compose a trigger with an AbilityAction.
 */
public abstract class AbilityTrigger : ScriptableObject {
    [Tooltip("Минимальный интервал между срабатываниями, сек (0 - без ограничения)")]
    public float cooldownSeconds;

    public abstract bool ShouldFire(AbilityTriggerContext ctx);

    public virtual void OnFired(AbilityTriggerContext ctx) {
        ctx.Runtime.LastFireTick = ctx.Frame.Tick;
    }

    protected bool CooldownReady(AbilityTriggerContext ctx) {
        if (cooldownSeconds <= 0f) return true;
        if (!ctx.Runtime.Fired) return true;
        return ctx.Frame.Tick >= ctx.Runtime.LastFireTick + SpellUtility.SecondsToTicks(cooldownSeconds);
    }
}
