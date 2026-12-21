using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Heal")]
public sealed class HealAction : AbilityAction {
    [MinValue(1)] public int amount = 10;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: лечение {amount}");
        HealUtility.Heal(fr, unit, amount);
    }
}
