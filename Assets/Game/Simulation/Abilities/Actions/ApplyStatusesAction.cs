using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Apply Statuses")]
public sealed class ApplyStatusesAction : AbilityAction {
    public StatusOnHit[] statuses;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        if (statuses == null || statuses.Length == 0) return;
        if (unit.TargetEntityId == 0) return;

        StatusUtility.EnqueueOnHit(s, statuses, unit.Id, unit.TargetEntityId);
    }
}
