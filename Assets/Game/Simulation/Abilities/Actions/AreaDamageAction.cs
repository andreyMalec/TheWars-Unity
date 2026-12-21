using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Area Damage")]
public sealed class AreaDamageAction : AbilityAction {
    [MinValue(0)] public int damage = 5;
    [MinValue(0.01f)] public float radius = 3f;
    public AffectSide side = AffectSide.Enemies;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        if (damage <= 0) return;

        var radiusSqr = radius * radius;
        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: {damage} урона по области r={radius} ({side})");

        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (!other.IsAlive) continue;
            if (!AffectSideUtility.Allows(side, unit.Team, other.Team)) continue;
            if ((other.Position - unit.Position).sqrMagnitude > radiusSqr) continue;

            s.DamageRequests.Enqueue(new DamageRequest {
                SourceEntityId = unit.Id,
                TargetEntityId = other.Id,
                Amount = damage,
                Source = DamageSource.Instant,
                HitPoint = other.Position,
                Side = side,
            });
        }
    }
}
