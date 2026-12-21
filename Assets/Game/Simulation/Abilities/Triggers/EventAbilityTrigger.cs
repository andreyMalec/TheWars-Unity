using NaughtyAttributes;
using UnityEngine;

/**
 * Срабатывает по событию: смена цели, смерть союзника/врага, убийство, пересечение/поглощение трупа,
 * появление юнита и т.д. eventsRequired > 1 - "при достижении порога" (N убийств, N трупов...).
 */
[CreateAssetMenu(menuName = "Game/Abilities/Triggers/Event")]
public sealed class EventAbilityTrigger : AbilityTrigger {
    public AbilityEventKind eventKind = AbilityEventKind.AllyDied;

    [Tooltip("Сколько событий нужно накопить для срабатывания")]
    [MinValue(1)] public int eventsRequired = 1;

    [Tooltip("Учитывать каждую сущность только один раз (Мародёр: один раз на труп)")]
    public bool oncePerEntity;

    [Tooltip("Сработать только один раз за жизнь (Ярость)")]
    public bool oncePerLife;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        var runtime = ctx.Runtime;
        if (oncePerLife && runtime.Fired) return false;
        if (ctx.Events == null) return false;

        for (var i = 0; i < ctx.Events.Count; i++) {
            var e = ctx.Events[i];
            if (e.Kind != eventKind) continue;
            if (oncePerEntity && e.OtherEntityId != 0 && !runtime.SeenEntities.Add(e.OtherEntityId)) continue;

            runtime.HitCount++;
            if (runtime.HitCount < Mathf.Max(1, eventsRequired)) continue;
            if (!CooldownReady(ctx)) continue;

            runtime.HitCount = 0;
            runtime.EventEntityId = e.OtherEntityId;
            return true;
        }

        return false;
    }
}
