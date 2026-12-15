using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Triggers/Distance")]
public sealed class DistanceAbilityTrigger : AbilityTrigger {
    [Tooltip("Дистанция между срабатываниями, м")]
    [MinValue(0.01f)] public float intervalMeters = 5f;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        var runtime = ctx.Runtime;
        var position = ctx.Unit.Position;

        if (!runtime.Initialized) {
            runtime.Initialized = true;
            runtime.LastPosition = position;
            return false;
        }

        var interval = Mathf.Max(0.01f, intervalMeters);
        runtime.Distance += (position - runtime.LastPosition).magnitude;
        runtime.LastPosition = position;

        if (runtime.Distance < interval) return false;

        runtime.Distance -= interval;
        return CooldownReady(ctx);
    }
}
