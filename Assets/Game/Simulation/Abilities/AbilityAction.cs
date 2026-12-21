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
    // Самый раненый союзник в радиусе (по доле здоровья, включая себя); нет раненых — никого
    MostWoundedAlly,
}

public static class AbilityActionTargetUtility {
    public const float DefaultAllyRadius = 6f;

    public static int Resolve(AbilityActionTarget target, UnitState unit, AbilityTriggerRuntime runtime) {
        return Resolve(null, target, unit, runtime, DefaultAllyRadius);
    }

    public static int Resolve(Frame fr, AbilityActionTarget target, UnitState unit, AbilityTriggerRuntime runtime,
        float allyRadius) {
        switch (target) {
            case AbilityActionTarget.Self:
                return unit.Id;
            case AbilityActionTarget.EventEntity:
                return runtime != null ? runtime.EventEntityId : 0;
            case AbilityActionTarget.MostWoundedAlly:
                return fr != null ? FindMostWoundedAlly(fr, unit, allyRadius) : 0;
            default:
                return unit.TargetEntityId;
        }
    }

    /** Союзник с наименьшей долей здоровья в радиусе (детерминированно: при равенстве — меньший id). */
    public static int FindMostWoundedAlly(Frame fr, UnitState unit, float radius) {
        var bestId = 0;
        var bestFraction = 1f;
        var radiusSqr = radius * radius;
        foreach (var pair in fr.Units) {
            var ally = pair.Value;
            if (!ally.IsAlive || ally.Team != unit.Team || ally.MaxHealth <= 0) continue;
            if (ally.Health >= ally.MaxHealth) continue;
            if ((ally.Position - unit.Position).sqrMagnitude > radiusSqr) continue;

            var fraction = ally.Health / (float)ally.MaxHealth;
            if (fraction < bestFraction || (Mathf.Approximately(fraction, bestFraction) && ally.Id < bestId)) {
                bestFraction = fraction;
                bestId = ally.Id;
            }
        }

        return bestId;
    }
}
