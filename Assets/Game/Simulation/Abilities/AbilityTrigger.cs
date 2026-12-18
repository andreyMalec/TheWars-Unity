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
}

public readonly struct AbilityTriggerContext {
    public readonly Simulation Simulation;
    public readonly Frame Frame;
    public readonly UnitState Unit;
    public readonly AbilityTriggerRuntime Runtime;
    // Юнит нанёс удар в этом тике
    public readonly bool HitThisTick;

    public AbilityTriggerContext(
        Simulation simulation,
        Frame frame,
        UnitState unit,
        AbilityTriggerRuntime runtime,
        bool hitThisTick
    ) {
        Simulation = simulation;
        Frame = frame;
        Unit = unit;
        Runtime = runtime;
        HitThisTick = hitThisTick;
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
        return ctx.Frame.Tick >= ctx.Runtime.LastFireTick + SpellUtility.SecondsToTicks(cooldownSeconds);
    }
}
