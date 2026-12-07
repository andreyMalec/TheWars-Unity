using UnityEngine;

public static class SpellUtility {
    public static int SecondsToTicks(float seconds) {
        return Mathf.Max(0, Mathf.RoundToInt(seconds * Simulation.TickRate));
    }

    public static void EnqueueTriggers(
        Simulation s,
        SpellSpawnTrigger[] triggers,
        SpellTriggerType type,
        Team team,
        int sourceEntityId,
        Vector2 position,
        Vector2 direction,
        int initialTargetEntityId = 0
    ) {
        if (triggers == null) return;

        for (var i = 0; i < triggers.Length; i++) {
            var trigger = triggers[i];
            if (trigger.spell == null) continue;
            if (trigger.type != type) continue;

            s.SpellSpawnRequests.Enqueue(new SpellSpawnRequest {
                Team = team,
                SpellConfigId = trigger.spell.id,
                Position = position,
                Direction = direction,
                SourceEntityId = sourceEntityId,
                InitialTargetEntityId = initialTargetEntityId
            });
        }
    }

    /**
     * Fires OnHit spell triggers of the entity that actually landed the hit:
     * projectiles use their own config, melee uses the attacker's config.
     */
    public static void EnqueueOnHit(
        Simulation s,
        Frame fr,
        int sourceEntityId,
        int projectileId,
        Vector2 position,
        Vector2 direction
    ) {
        if (projectileId != 0 && fr.TryFindProjectile(projectileId, out var projectile)) {
            var projectileConfig = fr.FindConfig<ProjectileConfig>(projectile.ConfigId);
            if (projectileConfig != null) {
                EnqueueTriggers(s, projectileConfig.spellTriggers, SpellTriggerType.OnHit, projectile.Team,
                    projectile.SourceEntityId, position, direction, projectile.TargetEntityId);
            }

            return;
        }

        if (sourceEntityId == 0) return;
        if (!fr.TryFindUnit(sourceEntityId, out var unit)) return;

        var unitConfig = fr.FindConfig<UnitConfig>(unit.ConfigId);
        if (unitConfig == null) return;

        EnqueueTriggers(s, unitConfig.spellTriggers, SpellTriggerType.OnHit, unit.Team, unit.Id, position,
            unit.Direction == UnitDirection.Right ? Vector2.right : Vector2.left);
    }
}