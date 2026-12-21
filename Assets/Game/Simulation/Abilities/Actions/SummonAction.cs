using NaughtyAttributes;
using UnityEngine;

/**
 * Призыв: создаёт временных юнитов рядом с призывателем. Призванные живут до конца боя,
 * не дают награды за убийство, не оставляют трупов и не докупаются.
 * Конфиг призываемого юнита должен быть в базе конфигов (UnitConfig) и отмечен Summon Only,
 * чтобы не попасть в магазин.
 */
[CreateAssetMenu(menuName = "Game/Abilities/Actions/Summon")]
public sealed class SummonAction : AbilityAction {
    public UnitConfig unit;
    [MinValue(1)] public int count = 1;

    [Tooltip("Расстояние от призывателя")]
    public float distance = 1.5f;

    [Tooltip("Максимум живых призванных этим юнитом одновременно (0 — без ограничения)")]
    public int maxAlive;

    public override void Execute(Simulation s, Frame fr, UnitState summoner) {
        if (unit == null) return;
        if (fr.FindConfig<UnitConfig>(unit.id) == null) {
            Debug.LogWarning($"[Summon] {unit.name} нет в базе конфигов — добавьте его в Config Database");
            return;
        }

        var alive = 0;
        if (maxAlive > 0) {
            foreach (var pair in fr.Units) {
                if (pair.Value.IsAlive && pair.Value.SummonerId == summoner.Id) alive++;
            }
        }

        var forward = summoner.Direction == UnitDirection.Right ? Vector2.right : Vector2.left;
        for (var i = 0; i < count; i++) {
            if (maxAlive > 0 && alive >= maxAlive) break;

            // Веером вокруг призывателя, детерминированно
            var angle = (i - (count - 1) * 0.5f) * 50f;
            var offset = (Vector2)(Quaternion.Euler(0f, 0f, angle) * forward) * distance;

            var summoned = UnitDeployUtility.CreateUnit(fr, summoner.Team, unit, summoner.HomeCell);
            summoned.Temporary = true;
            summoned.SummonerId = summoner.Id;
            summoned.Position = summoner.Position.Flat + offset;
            summoned.LastTargetPosition = summoned.Position;
            summoned.NeedsSeparation = true;
            fr.AddUnit(summoned);
            alive++;

            SimLog.Log(LogCategory.Ability, $"{SimLog.Name(summoner)} {name}: призывает {SimLog.Name(summoned)}");
            s.Events.Publish(new UnitEvent.Spawned(summoned.Id));
        }
    }
}
