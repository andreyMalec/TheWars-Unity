using UnityEngine;

/**
 * Strategy for what a unit ability does when its trigger fires.
 */
public abstract class AbilityAction : ScriptableObject {
    public abstract void Execute(Simulation s, Frame fr, UnitState unit);
}
