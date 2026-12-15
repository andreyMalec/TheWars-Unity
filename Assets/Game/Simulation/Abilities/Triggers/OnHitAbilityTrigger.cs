using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Triggers/On Hit")]
public sealed class OnHitAbilityTrigger : AbilityTrigger {
    [Tooltip("Сколько ударов должно пройти, чтобы способность сработала")]
    [MinValue(1)] public int hitsRequired = 1;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        if (!ctx.HitThisTick) return false;
        if (!CooldownReady(ctx)) return false;

        var runtime = ctx.Runtime;
        runtime.HitCount++;
        if (runtime.HitCount < Mathf.Max(1, hitsRequired)) return false;

        runtime.HitCount = 0;
        return true;
    }
}
