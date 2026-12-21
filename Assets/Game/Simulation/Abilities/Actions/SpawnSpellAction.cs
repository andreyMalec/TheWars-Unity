using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Spawn Spell")]
public sealed class SpawnSpellAction : AbilityAction {
    public SpellConfig spell;
    [Tooltip("Направление к текущей цели; если цели нет - по направлению взгляда юнита")]
    public bool aimAtTarget = true;
    public float forwardOffset;

    [Tooltip("Где создать спелл: Self — у юнита; CurrentTarget / EventEntity / MostWoundedAlly — у этой сущности")]
    public AbilityActionTarget spawnAt = AbilityActionTarget.Self;

    [Tooltip("Радиус поиска для MostWoundedAlly")]
    public float allyRadius = AbilityActionTargetUtility.DefaultAllyRadius;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        Execute(s, fr, unit, null);
    }

    public override void Execute(Simulation s, Frame fr, UnitState unit, AbilityTriggerRuntime runtime) {
        if (spell == null) return;

        var direction = unit.Direction == UnitDirection.Right ? Vector2.right : Vector2.left;
        if (aimAtTarget && unit.TargetEntityId != 0 &&
            fr.TryGetEntityPosition(unit.TargetEntityId, out var targetPosition)) {
            var delta = targetPosition - unit.Position;
            if (delta.sqrMagnitude > 0.0001f) {
                direction = delta.normalized;
            }
        }

        var origin = unit.Position;
        if (spawnAt != AbilityActionTarget.Self) {
            var atId = AbilityActionTargetUtility.Resolve(fr, spawnAt, unit, runtime, allyRadius);
            if (atId == 0 || !fr.TryGetEntityPosition(atId, out origin)) {
                SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: нет точки для спелла ({spawnAt})");
                return;
            }
        }

        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: создаёт спелл {spell.name}");
        s.SpellSpawnRequests.Enqueue(new SpellSpawnRequest {
            Team = unit.Team,
            SpellConfigId = spell.id,
            Position = origin + direction * forwardOffset,
            Direction = direction,
            SourceEntityId = unit.Id,
            InitialTargetEntityId = aimAtTarget ? unit.TargetEntityId : 0,
        });
    }
}
