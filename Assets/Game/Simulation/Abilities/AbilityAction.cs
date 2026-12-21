using UnityEngine;

/**
 * Strategy for what a unit ability does when its trigger fires.
 */
public abstract class AbilityAction : ScriptableObject {
    public abstract void Execute(Simulation s, Frame fr, UnitState unit);

    /** Вызывается AbilitySystem; runtime содержит сущность события (EventEntityId) и прочее состояние триггера. */
    public virtual void Execute(Simulation s, Frame fr, UnitState unit, AbilityTriggerRuntime runtime) {
        Execute(s, fr, unit);
    }
}

public enum AbilityActionTarget {
    // Текущая цель юнита
    CurrentTarget,
    // Сам юнит
    Self,
    // Сущность из события триггера (атакующий, жертва, союзник...)
    EventEntity,
}

public static class AbilityActionTargetUtility {
    public static int Resolve(AbilityActionTarget target, UnitState unit, AbilityTriggerRuntime runtime) {
        switch (target) {
            case AbilityActionTarget.Self:
                return unit.Id;
            case AbilityActionTarget.EventEntity:
                return runtime != null ? runtime.EventEntityId : 0;
            default:
                return unit.TargetEntityId;
        }
    }
}
