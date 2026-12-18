using System.Collections.Generic;
using UnityEngine;

public sealed class DeathSystem : ISystem {
    private readonly List<int> _removeBuffer = new List<int>();
    private const int CorpseTicks = 2 * Simulation.TickRate;

    public void Run(Simulation s, Frame fr) {
        while (s.ProjectileRemovalRequests.Count > 0) {
            fr.RemoveProjectile(s.ProjectileRemovalRequests.Dequeue());
        }

        _removeBuffer.Clear();
        foreach (var (id, unit) in fr.Units) {
            if (unit.Health <= 0 && unit.IsAlive) {
                unit.IsAlive = false;
                unit.DeathTick = fr.Tick;
                EnqueueCorpse(s, unit);
                s.Events.Publish(new UnitEvent.DeathStarted(unit.Id));
            } else if (!unit.IsAlive && unit.DeathTick + CorpseTicks <= fr.Tick) {
                _removeBuffer.Add(id);
            }
        }

        for (var i = 0; i < _removeBuffer.Count; i++) {
            fr.RemoveUnit(_removeBuffer[i]);
            Debug.Log(
                $"[DeathSystem] Unit (ID {_removeBuffer[i]}) has been removed from the world due to zero health.");
        }

        // Смерть очарованного юнита сбрасывает чарм (иначе могут остаться висячие ссылки на его команду)
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.CharmedByStatus) continue;
            if (unit.IsAlive) continue;

            unit.Team = unit.CharmOriginalTeam;
            unit.CharmedByStatus = false;
            unit.NeedsSeparation = false;
            unit.WasFeared = false;
        }

        foreach (var pair in fr.Bases) {
            if (pair.Value.Health <= 0) {
                // TODO win/lose
            }
        }
    }

    /**
     * Труп появляется сразу в точке смерти. Крупные юниты (тег Big) весят больше
     * и быстрее образуют большую кучу/гору. Теги трупа выводятся из тегов юнита
     * через маппинг в CorpseConfig (Живое -> Свежий, Механическое -> Механический...).
     */
    private static void EnqueueCorpse(Simulation s, UnitState unit) {
        var corpseConfig = s.World.corpseConfig;
        if (corpseConfig == null) return;

        var weight = unit.Tags.Has(corpseConfig.bigTag) ? corpseConfig.bigUnitWeight : 1;
        var unitTagArray = new UnitTag[unit.Tags.Tags.Count];
        for (var i = 0; i < unitTagArray.Length; i++) {
            unitTagArray[i] = unit.Tags.Tags[i];
        }

        s.CorpseSpawnRequests.Enqueue(new CorpseSpawnRequest {
            Team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team,
            Position = unit.Position,
            Weight = weight,
            SourceUnitConfigId = unit.ConfigId,
            Tags = corpseConfig.TagsFor(unitTagArray),
        });
    }
}