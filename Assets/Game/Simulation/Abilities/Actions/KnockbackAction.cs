using NaughtyAttributes;
using UnityEngine;

/**
 * Отбрасывание: отталкивает цель (или всех врагов в радиусе) от юнита.
 * Отброс плавный: distance проходится за durationSeconds, в это время юнит не ходит сам.
 */
[CreateAssetMenu(menuName = "Game/Abilities/Actions/Knockback")]
public sealed class KnockbackAction : AbilityAction {
    [Tooltip("Кого отбрасывать (если radius = 0)")]
    public AbilityActionTarget target = AbilityActionTarget.CurrentTarget;

    [Tooltip("> 0 — отбросить всех врагов в этом радиусе вокруг юнита вместо одной цели")]
    public float radius;

    [MinValue(0f)] public float distance = 2f;
    [MinValue(0.01f)] public float durationSeconds = 0.25f;

    [Tooltip("Юниты с этими тегами не отбрасываются (например, Big)")]
    public UnitTag[] immuneTags;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        Execute(s, fr, unit, null);
    }

    public override void Execute(Simulation s, Frame fr, UnitState unit, AbilityTriggerRuntime runtime) {
        if (distance <= 0f) return;

        if (radius > 0f) {
            var radiusSqr = radius * radius;
            foreach (var pair in fr.Units) {
                var other = pair.Value;
                if (!other.IsAlive || other.Team == unit.Team) continue;
                if ((other.Position - unit.Position).sqrMagnitude > radiusSqr) continue;
                Push(fr, unit, other);
            }

            return;
        }

        var targetId = AbilityActionTargetUtility.Resolve(fr, target, unit, runtime,
            AbilityActionTargetUtility.DefaultAllyRadius);
        if (targetId != 0 && fr.TryFindUnit(targetId, out var victim) && victim.IsAlive && victim.Team != unit.Team) {
            Push(fr, unit, victim);
        }
    }

    private void Push(Frame fr, UnitState source, UnitState victim) {
        if (immuneTags != null) {
            for (var i = 0; i < immuneTags.Length; i++) {
                if (immuneTags[i] != null && victim.Tags.Has(immuneTags[i])) return;
            }
        }

        Vector2 delta = victim.Position - source.Position;
        var direction = delta.sqrMagnitude > 0.0001f
            ? delta.normalized
            : (source.Direction == UnitDirection.Right ? Vector2.right : Vector2.left);

        var ticks = Mathf.Max(1, SpellUtility.SecondsToTicks(durationSeconds));
        victim.KnockbackVelocity = direction * (distance / ticks);
        victim.KnockbackTicks = ticks;
        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(source)} {name}: отбрасывает {SimLog.Name(victim)} на {distance}");
    }
}
