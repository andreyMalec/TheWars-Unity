using NaughtyAttributes;
using UnityEngine;

public enum AbilityCondition {
    // Юнит не атакует (Непробиваемый)
    NotAttacking,
    // Рядом нет живых союзников (При отсутствии союзников)
    Alone,
    // Союзников больше, чем врагов (численное превосходство)
    AlliesOutnumber,
    // Врагов больше, чем союзников
    EnemiesOutnumber,
}

/**
 * Срабатывает, пока выполняется условие (раз в recheckSeconds), либо только в момент,
 * когда условие стало истинным. Для постоянного эффекта "пока условие" используйте
 * Apply Statuses на себя со статусом длительностью чуть больше recheckSeconds и Stacking = Refresh.
 */
[CreateAssetMenu(menuName = "Game/Abilities/Triggers/Condition")]
public sealed class ConditionAbilityTrigger : AbilityTrigger {
    public AbilityCondition condition;

    [Tooltip("Радиус подсчёта союзников/врагов, 0 - всё поле")]
    [MinValue(0f)] public float radius = 5f;

    [Tooltip("На сколько одна сторона должна превосходить другую")]
    [MinValue(1)] public int margin = 1;

    [Tooltip("Как часто проверять условие, сек")]
    [MinValue(0f)] public float recheckSeconds = 0.25f;

    [Tooltip("Срабатывать только в момент, когда условие стало истинным")]
    public bool onlyOnBecomeTrue;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        var runtime = ctx.Runtime;
        if (ctx.Frame.Tick < runtime.NextTick) return false;
        runtime.NextTick = ctx.Frame.Tick + Mathf.Max(1, SpellUtility.SecondsToTicks(recheckSeconds));

        var value = Evaluate(ctx);
        var wasTrue = runtime.ConditionWasTrue;
        runtime.ConditionWasTrue = value;

        if (!value) return false;
        if (onlyOnBecomeTrue && wasTrue) return false;
        return CooldownReady(ctx);
    }

    private bool Evaluate(AbilityTriggerContext ctx) {
        var unit = ctx.Unit;
        var fr = ctx.Frame;

        if (condition == AbilityCondition.NotAttacking) {
            return !unit.Attack.IsAttacking(fr);
        }

        var allies = 0;
        var enemies = 0;
        var radiusSqr = radius * radius;

        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (other == unit || !other.IsAlive) continue;
            if (radius > 0f && other.Position.FlatSqrDistanceTo(unit.Position) > radiusSqr) continue;

            if (other.Team == unit.Team) {
                allies++;
            } else {
                enemies++;
            }
        }

        switch (condition) {
            case AbilityCondition.Alone:
                return allies == 0;
            case AbilityCondition.AlliesOutnumber:
                // Сам юнит тоже считается своей стороной
                return allies + 1 >= enemies + margin;
            case AbilityCondition.EnemiesOutnumber:
                return enemies >= allies + 1 + margin;
            default:
                return false;
        }
    }
}
