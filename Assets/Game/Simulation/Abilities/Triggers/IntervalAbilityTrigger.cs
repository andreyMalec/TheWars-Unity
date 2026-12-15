using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Triggers/Interval")]
public sealed class IntervalAbilityTrigger : AbilityTrigger {
    [Tooltip("Интервал между срабатываниями, сек")]
    [MinValue(0.01f)] public float intervalSeconds = 5f;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        var runtime = ctx.Runtime;
        var interval = SpellUtility.SecondsToTicks(Mathf.Max(0.01f, intervalSeconds));

        if (!runtime.Initialized) {
            runtime.Initialized = true;
            runtime.NextTick = ctx.Frame.Tick + interval;
            return false;
        }

        if (ctx.Frame.Tick < runtime.NextTick) return false;

        runtime.NextTick = ctx.Frame.Tick + interval;
        return true;
    }
}
