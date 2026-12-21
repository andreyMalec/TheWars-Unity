using NaughtyAttributes;
using UnityEngine;

public enum ProximityMode {
    // Столкновение с врагом (контакт коллайдеров)
    EnemyContact,
    // Союзник проходит рядом (движется в радиусе)
    AllyPassing,
}

/**
 * Срабатывает, когда юнит другого типа впервые оказывается рядом (вход в радиус).
 * Пока юнит остаётся рядом, повторно триггер на него не срабатывает.
 */
[CreateAssetMenu(menuName = "Game/Abilities/Triggers/Proximity")]
public sealed class ProximityAbilityTrigger : AbilityTrigger {
    public ProximityMode mode;

    [Tooltip("Дополнительная дистанция к сумме радиусов юнитов")]
    [MinValue(0f)] public float extraDistance = 0.1f;

    public override bool ShouldFire(AbilityTriggerContext ctx) {
        var unit = ctx.Unit;
        var fr = ctx.Frame;
        var runtime = ctx.Runtime;
        var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
        if (config == null) return false;

        var radius = config.movementCenter.x;
        var fired = false;

        foreach (var pair in fr.Units) {
            var other = pair.Value;
            var near = IsCandidate(fr, unit, other) && IsNear(fr, unit, other, radius);

            if (!near) {
                runtime.Inside.Remove(other.Id);
                continue;
            }

            if (!runtime.Inside.Add(other.Id)) continue;
            if (fired || !CooldownReady(ctx)) continue;

            runtime.EventEntityId = other.Id;
            fired = true;
        }

        return fired;
    }

    private bool IsCandidate(Frame fr, UnitState unit, UnitState other) {
        if (other == unit || !other.IsAlive) return false;

        if (mode == ProximityMode.EnemyContact) {
            return other.Team != unit.Team && !other.Abilities.IsInvisible(fr.Tick);
        }

        return other.Team == unit.Team && other.IsMoving;
    }

    private bool IsNear(Frame fr, UnitState unit, UnitState other, float radius) {
        var otherConfig = fr.FindConfig<UnitConfig>(other.ConfigId);
        var otherRadius = otherConfig != null ? otherConfig.movementCenter.x : 0f;
        var reach = radius + otherRadius + extraDistance;
        return other.Position.FlatSqrDistanceTo(unit.Position) <= reach * reach;
    }
}
