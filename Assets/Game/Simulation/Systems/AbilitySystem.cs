using UnityEngine;

public sealed class AbilitySystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var abilities = unit.Abilities;
            if (!abilities.Has(UnitAbility.Invisible)) continue;
            if (abilities.InvisibleUntilTick == 0) continue;
            if (fr.Tick < abilities.InvisibleUntilTick) continue;

            abilities.InvisibleUntilTick = 0;
            TryAssassinate(s, fr, unit);
        }
    }

    private void TryAssassinate(Simulation s, Frame fr, UnitState unit) {
        var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
        var mirrored = UnitColliderUtility.IsMirrored(unit.Direction);
        var facingSign = mirrored ? -1f : 1f;

        UnitColliderUtility.GetWorldColliderBox(
            config.colliderBox, unit.Position, mirrored, out var selfMin, out var selfMax);

        // Same melee box as UnitWeaponSystem: anchored at the unit origin, extending attackRangeMelee
        // in the facing direction with the unit's own collider height.
        var meleeFar = unit.Position.x + config.attackRangeMelee * facingSign;
        var meleeMin = new Vector2(Mathf.Min(unit.Position.x, meleeFar), selfMin.y);
        var meleeMax = new Vector2(Mathf.Max(unit.Position.x, meleeFar), selfMax.y);

        UnitState best = null;
        var bestDistanceSqr = float.MaxValue;

        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (other.Team == unit.Team || !other.IsAlive) continue;
            if (!fr.GetEntityWorldBounds(other.Id, out var otherMin, out var otherMax)) continue;
            if (!AabbUtility.Intersects(meleeMin, meleeMax, otherMin, otherMax)) continue;

            var distanceSqr = (other.Position - unit.Position).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr) continue;

            best = other;
            bestDistanceSqr = distanceSqr;
        }

        if (best == null) return;

        s.DamageRequests.Enqueue(new DamageRequest {
            SourceEntityId = unit.Id,
            TargetEntityId = best.Id,
            Amount = best.Health,
            Source = DamageSource.Instant,
            Side = AffectSide.Enemies,
        });
    }
}
