using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Deal Damage")]
public sealed class DealDamageAction : AbilityAction {
    [MinValue(0)] public int damage = 5;
    public AffectSide side = AffectSide.Enemies;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        if (damage <= 0) return;
        if (unit.TargetEntityId == 0) return;

        fr.TryGetEntityPosition(unit.TargetEntityId, out var hitPoint);
        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: {damage} урона по {SimLog.Name(unit.TargetEntityId)}");

        s.DamageRequests.Enqueue(new DamageRequest {
            SourceEntityId = unit.Id,
            TargetEntityId = unit.TargetEntityId,
            Amount = damage,
            Source = DamageSource.Instant,
            HitPoint = hitPoint,
            Side = side,
        });
    }
}
