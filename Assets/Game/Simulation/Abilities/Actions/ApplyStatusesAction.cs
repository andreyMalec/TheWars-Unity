using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Apply Statuses")]
public sealed class ApplyStatusesAction : AbilityAction {
    public StatusOnHit[] statuses;

    [Tooltip("На кого накладывать. Для Self статус должен иметь Side = Allies или Everything")]
    public AbilityActionTarget target = AbilityActionTarget.CurrentTarget;

    [Tooltip("Радиус поиска для MostWoundedAlly")]
    public float allyRadius = AbilityActionTargetUtility.DefaultAllyRadius;

    [Tooltip("Накладывать на одну и ту же цель только один раз за бой (Особое тело)")]
    public bool oncePerTarget;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        Execute(s, fr, unit, null);
    }

    public override void Execute(Simulation s, Frame fr, UnitState unit, AbilityTriggerRuntime runtime) {
        if (statuses == null || statuses.Length == 0) return;

        var targetId = AbilityActionTargetUtility.Resolve(fr, target, unit, runtime, allyRadius);
        if (targetId == 0) {
            SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: нет цели ({target})");
            return;
        }

        if (oncePerTarget && runtime != null && !runtime.ActionTargets.Add(targetId)) {
            SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: на {SimLog.Name(targetId)} уже накладывалось");
            return;
        }

        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: статусы на {SimLog.Name(targetId)} ({target})");

        StatusUtility.EnqueueOnHit(s, statuses, unit.Id, targetId);
    }
}
