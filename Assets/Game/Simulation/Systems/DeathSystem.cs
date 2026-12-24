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
                SimLog.Log(LogCategory.Death,
                    $"{SimLog.Name(unit)} погиб, убийца {SimLog.Name(unit.LastDamageSourceId)}");
                // Призванные исчезают без трупа
                if (!unit.IsSummoned) EnqueueCorpse(s, unit);
                EnqueuePoisonClouds(s, fr, unit);
                s.Events.Publish(new UnitEvent.DeathStarted(unit.Id));
                if (!unit.IsSummoned) BattleStatsUtility.Record(fr, unit.Id, BattleStat.Deaths, 1);
                BattleStatsUtility.Record(fr, unit.LastDamageSourceId, BattleStat.Kills, 1);
                s.Events.Publish(new UnitEvent.Died(unit.Id, OriginalTeam(unit), unit.LastDamageSourceId));
            } else if (!unit.IsAlive && unit.DeathTick + CorpseTicks <= fr.Tick) {
                _removeBuffer.Add(id);
            }
        }

        for (var i = 0; i < _removeBuffer.Count; i++) {
            fr.RemoveUnit(_removeBuffer[i]);
            SimLog.Log(LogCategory.Death, $"Unit#{_removeBuffer[i]} удалён из мира");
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

    private static Team OriginalTeam(UnitState unit) {
        return unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
    }

    /**
     * Отравление: на месте смерти появляется ядовитая область (спелл из статуса).
     * Спелл принадлежит команде отравителя, чтобы бить союзников погибшего.
     */
    private static void EnqueuePoisonClouds(Simulation s, Frame fr, UnitState unit) {
        var statuses = unit.Statuses.Statuses;
        for (var i = 0; i < statuses.Count; i++) {
            var active = statuses[i];
            if (active.Spec.Type != StatusEffectType.Poisoned) continue;
            if (active.Spec.DeathSpellId == default) continue;

            if (!fr.TryGetEntityTeam(active.SourceEntityId, out var team)) {
                team = OriginalTeam(unit) == Team.Left ? Team.Right : Team.Left;
            }

            SimLog.Log(LogCategory.Status,
                $"{SimLog.Name(unit)} умер отравленным [{active.Spec.Name}]: ядовитая область команды {team}");
            s.SpellSpawnRequests.Enqueue(new SpellSpawnRequest {
                Team = team,
                SpellConfigId = active.Spec.DeathSpellId,
                Position = unit.Position,
                Direction = unit.Direction == UnitDirection.Right ? Vector2.right : Vector2.left,
                SourceEntityId = active.SourceEntityId,
            });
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