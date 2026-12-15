using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Triggers/Health Threshold")]
public sealed class HealthThresholdAbilityTrigger : AbilityTrigger {
    [Tooltip("Доля здоровья, ниже которой срабатывает способность")]
    [Range(0f, 1f)] public float healthThreshold = 0.3f;

    [Tooltip("Срабатывать только один раз")]
    public bool onlyOnce = true;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        if (onlyOnce && ctx.Runtime.Fired) return false;
        if (ctx.Unit.MaxHealth <= 0) return false;
        if (ctx.Unit.Health > ctx.Unit.MaxHealth * healthThreshold) return false;
        return CooldownReady(ctx);
    }
}
