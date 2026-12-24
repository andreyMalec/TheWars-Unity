using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Heal")]
public sealed class HealAction : AbilityAction {
    [MinValue(1)] public int amount = 10;

    [Tooltip("Кого лечить: Self — себя, MostWoundedAlly — самого раненого союзника в радиусе")]
    public AbilityActionTarget target = AbilityActionTarget.Self;

    [Tooltip("Радиус поиска для MostWoundedAlly")]
    public float allyRadius = AbilityActionTargetUtility.DefaultAllyRadius;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        Execute(s, fr, unit, null);
    }

    public override void Execute(Simulation s, Frame fr, UnitState unit, AbilityTriggerRuntime runtime) {
        var targetId = AbilityActionTargetUtility.Resolve(fr, target, unit, runtime, allyRadius);
        if (targetId == 0 || !fr.TryFindUnit(targetId, out var healed)) {
            SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: некого лечить ({target})");
            return;
        }

        // Лечить можно только своих
        if (healed.Team != unit.Team) return;
        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: лечение {amount} -> {SimLog.Name(healed)}");
        HealUtility.Heal(fr, healed, amount, unit.Id);
    }
}
