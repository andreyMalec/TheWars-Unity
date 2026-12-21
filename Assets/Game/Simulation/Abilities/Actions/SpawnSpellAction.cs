using UnityEngine;

[CreateAssetMenu(menuName = "Game/Abilities/Actions/Spawn Spell")]
public sealed class SpawnSpellAction : AbilityAction {
    public SpellConfig spell;
    [Tooltip("Направление к текущей цели; если цели нет - по направлению взгляда юнита")]
    public bool aimAtTarget = true;
    public float forwardOffset;

    public override void Execute(Simulation s, Frame fr, UnitState unit) {
        if (spell == null) return;

        var direction = unit.Direction == UnitDirection.Right ? Vector2.right : Vector2.left;
        if (aimAtTarget && unit.TargetEntityId != 0 &&
            fr.TryGetEntityPosition(unit.TargetEntityId, out var targetPosition)) {
            var delta = targetPosition - unit.Position;
            if (delta.sqrMagnitude > 0.0001f) {
                direction = delta.normalized;
            }
        }

        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} {name}: создаёт спелл {spell.name}");
        s.SpellSpawnRequests.Enqueue(new SpellSpawnRequest {
            Team = unit.Team,
            SpellConfigId = spell.id,
            Position = unit.Position + direction * forwardOffset,
            Direction = direction,
            SourceEntityId = unit.Id,
            InitialTargetEntityId = aimAtTarget ? unit.TargetEntityId : 0,
        });
    }
}
