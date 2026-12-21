using NaughtyAttributes;
using UnityEngine;

public enum OnHitTriggerMode {
    // Юнит получил удар (поведение по умолчанию, как было раньше)
    DamageTaken,
    // Юнит совершил атаку: "каждый N-й удар" (Хитрый, Заклинатель)
    AttackLanded,
}

[CreateAssetMenu(menuName = "Game/Abilities/Triggers/On Hit")]
public sealed class OnHitAbilityTrigger : AbilityTrigger {
    public OnHitTriggerMode mode = OnHitTriggerMode.DamageTaken;

    [Tooltip("Сколько ударов должно пройти, чтобы способность сработала")]
    [MinValue(1)] public int hitsRequired = 1;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        int hits;
        if (mode == OnHitTriggerMode.AttackLanded) {
            hits = ctx.CountEvents(AbilityEventKind.AttackLanded);
        } else {
            hits = ctx.HitThisTick ? 1 : 0;
        }

        if (hits == 0) return false;
        if (!CooldownReady(ctx)) return false;

        var runtime = ctx.Runtime;
        runtime.HitCount += hits;
        if (runtime.HitCount < Mathf.Max(1, hitsRequired)) return false;

        runtime.HitCount = 0;
        runtime.EventEntityId = LastOther(ctx, mode == OnHitTriggerMode.AttackLanded
            ? AbilityEventKind.AttackLanded
            : AbilityEventKind.DamageTaken);
        return true;
    }

    private static int LastOther(AbilityTriggerContext ctx, AbilityEventKind kind) {
        if (ctx.Events == null) return 0;
        for (var i = ctx.Events.Count - 1; i >= 0; i--) {
            if (ctx.Events[i].Kind == kind) return ctx.Events[i].OtherEntityId;
        }

        return 0;
    }
}
