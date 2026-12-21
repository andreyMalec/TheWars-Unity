using System.Collections.Generic;
using UnityEngine;

/**
 * Пассивные способности юнитов (флаги UnitAbility), которые работают каждый тик:
 *   - Легионер: +% урона за каждого союзника-легионера;
 *   - Пожиратель трупов: вместо атаки поглощает ближайший труп и лечится;
 *   - Воскрешатель: проходя через труп союзника, воскрешает его;
 *   - Вдохновлённый: убив врага, получает одну из его способностей;
 *   - Предсмертный удар: умирает, если так и не смог атаковать за отведённое время.
 * Здесь же определяется пересечение юнитом трупов (событие CorpseCrossed для триггеров).
 */
public sealed class UnitAbilitySystem : ISystem, IEventListener<UnitEvent> {
    private readonly struct Kill {
        public readonly int KillerId;
        public readonly int VictimId;

        public Kill(int killerId, int victimId) {
            KillerId = killerId;
            VictimId = victimId;
        }
    }

    private readonly struct Resurrection {
        public readonly int ResurrecterId;
        public readonly int CorpseId;

        public Resurrection(int resurrecterId, int corpseId) {
            ResurrecterId = resurrecterId;
            CorpseId = corpseId;
        }
    }

    private readonly List<Kill> _kills = new();
    private readonly List<Resurrection> _resurrections = new();
    private readonly List<int> _touching = new();
    private readonly List<AbilityConfig> _candidateConfigs = new();

    public void Init(Simulation simulation) {
        simulation.Events.Subscribe(this);
    }

    public void OnEvent(UnitEvent e) {
        if (e is UnitEvent.Died died && died.KillerEntityId != 0) {
            _kills.Add(new Kill(died.KillerEntityId, died.EntityId));
        }
    }

    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) {
            _kills.Clear();
            return;
        }

        ProcessKills(fr);

        _resurrections.Clear();
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;

            TickDyingStrike(fr, unit);
            UpdateLegion(fr, unit, config);
            TrackCorpses(s, fr, unit, config);
            TryEatCorpse(s, fr, unit, config);
        }

        ProcessResurrections(s, fr);
    }

    private static void TickDyingStrike(Frame fr, UnitState unit) {
        var abilities = unit.Abilities;
        if (!abilities.DyingStrikeActive) return;
        if (fr.Tick < abilities.DyingStrikeDeadlineTick) return;

        abilities.DyingStrikeActive = false;
        unit.Health = 0;
        SimLog.Log(LogCategory.Ability, $"{SimLog.Name(unit)} не успел атаковать (Предсмертный удар) и умирает");
    }

    private static void UpdateLegion(Frame fr, UnitState unit, UnitConfig config) {
        unit.Stats.RemoveModifiers(StatModifierSource.Ability);
        if (!unit.Abilities.Has(UnitAbility.Legionnaire)) {
            unit.Abilities.LegionAllies = 0;
            return;
        }

        var allies = 0;
        foreach (var pair in fr.Units) {
            var other = pair.Value;
            if (other == unit || !other.IsAlive || other.Team != unit.Team) continue;
            if (other.Abilities.Has(UnitAbility.Legionnaire)) allies++;
        }

        if (allies != unit.Abilities.LegionAllies) {
            SimLog.Log(LogCategory.Ability,
                $"Легионер {SimLog.Name(unit)}: союзников-легионеров {unit.Abilities.LegionAllies} -> {allies}");
            unit.Abilities.LegionAllies = allies;
        }

        if (allies == 0) return;

        var legion = unit.Abilities.ParamsFor(UnitAbility.Legionnaire, config);
        unit.Stats.AddModifier(new StatModifier(
            StatType.Damage,
            StatModifierMode.AdditivePercent,
            legion.legionDamagePerAlly * allies,
            StatModifierSource.Ability));
    }

    /**
     * Юнит "проходит через" кучу, когда его круг движения пересекает круг кучи.
     * Событие публикуется один раз при входе; Воскрешатель проверяет все кучи, в которых стоит.
     */
    private void TrackCorpses(Simulation s, Frame fr, UnitState unit, UnitConfig config) {
        var radius = config.movementCenter.x;
        _touching.Clear();

        // Воскрешатель дотягивается до трупа на resurrectRange дальше касания
        var resurrectReach = unit.Abilities.Has(UnitAbility.Resurrecter)
            ? Mathf.Max(0f, unit.Abilities.ParamsFor(UnitAbility.Resurrecter, config).resurrectRange)
            : 0f;

        foreach (var pair in fr.Corpses) {
            var corpse = pair.Value;
            if (corpse.Health <= 0 || !corpse.HasParts) continue;

            var touch = radius + CorpseUtility.Radius(fr, corpse) + CorpseInteractionUtility.TouchTolerance;
            var distanceSqr = corpse.Position.FlatSqrDistanceTo(unit.Position);

            if (resurrectReach > 0f && distanceSqr <= (touch + resurrectReach) * (touch + resurrectReach)) {
                TryQueueResurrection(fr, unit, corpse);
            }

            if (distanceSqr > touch * touch) continue;

            _touching.Add(corpse.Id);
            if (!unit.TouchingCorpses.Contains(corpse.Id)) {
                SimLog.Log(LogCategory.Corpse, $"{SimLog.Name(unit)} проходит через Corpse#{corpse.Id} ({corpse.Members.Count} трупов)");
                s.Events.Publish(new UnitEvent.CorpseCrossed(unit.Id, corpse.Id));
            }
        }

        unit.TouchingCorpses.Clear();
        for (var i = 0; i < _touching.Count; i++) {
            unit.TouchingCorpses.Add(_touching[i]);
        }
    }

    private void TryQueueResurrection(Frame fr, UnitState unit, CorpseState corpse) {
        var abilities = unit.Abilities;
        if (!abilities.Has(UnitAbility.Resurrecter)) return;
        if (fr.Tick < abilities.ResurrectReadyTick) return;

        var config = abilities.ParamsFor(UnitAbility.Resurrecter, fr.FindConfig<UnitConfig>(unit.ConfigId));
        if (config == null) return;

        var team = OriginalTeam(unit);
        if (!CorpseUtility.HasPart(corpse, part => CorpseInteractionUtility.CanResurrect(fr, part, team, config))) return;

        abilities.ResurrectReadyTick = fr.Tick + Mathf.Max(1, SpellUtility.SecondsToTicks(config.resurrectCooldown));
        SimLog.Log(LogCategory.Ability, $"Воскрешатель {SimLog.Name(unit)} нашёл труп союзника в Corpse#{corpse.Id}");
        _resurrections.Add(new Resurrection(unit.Id, corpse.Id));
    }


    /**
     * Воскрешение создаёт нового юнита на месте трупа. Если на своей половине есть свободная клетка,
     * юнит остаётся в армии после боя, иначе он временный и исчезает в конце боя.
     */
    private void ProcessResurrections(Simulation s, Frame fr) {
        for (var i = 0; i < _resurrections.Count; i++) {
            var resurrection = _resurrections[i];
            if (!fr.TryFindUnit(resurrection.ResurrecterId, out var resurrecter) || !resurrecter.IsAlive) continue;
            if (!fr.TryFindCorpse(resurrection.CorpseId, out var corpse) || corpse.Health <= 0) continue;

            var config = resurrecter.Abilities.ParamsFor(UnitAbility.Resurrecter,
                fr.FindConfig<UnitConfig>(resurrecter.ConfigId));
            if (config == null) continue;

            var team = OriginalTeam(resurrecter);
            if (!CorpseUtility.TakePart(fr, corpse, part => CorpseInteractionUtility.CanResurrect(fr, part, team, config), out var taken)) {
                continue;
            }

            var unitConfig = fr.FindConfig<UnitConfig>(taken.SourceUnitConfigId);
            var temporary = !UnitDeployUtility.TryFindFirstFreeCell(fr, team, out var cell);

            var revived = UnitDeployUtility.CreateUnit(fr, team, unitConfig, cell);
            revived.Temporary = temporary;
            revived.Position = corpse.Position.Flat;
            revived.LastTargetPosition = revived.Position;
            revived.Health = Mathf.Clamp(Mathf.RoundToInt(revived.MaxHealth * config.resurrectHealth), 1,
                revived.MaxHealth);
            fr.AddUnit(revived);
            SimLog.Log(LogCategory.Ability,
                $"Воскрешатель {SimLog.Name(resurrecter)} воскресил {SimLog.Name(revived)} с HP {SimLog.Hp(revived)}" +
                $"{(temporary ? " (временно: нет свободной клетки)" : $" на клетке {cell}")}");

            s.Events.Publish(new UnitEvent.Spawned(revived.Id));
            s.Events.Publish(new UnitEvent.CorpseConsumed(resurrecter.Id, corpse.Id));
        }

        _resurrections.Clear();
    }

    /** Пожиратель трупов: когда атака готова и юнит ранен, вместо атаки съедает ближайший труп. */
    private static void TryEatCorpse(Simulation s, Frame fr, UnitState unit, UnitConfig config) {
        var abilities = unit.Abilities;
        if (!abilities.Has(UnitAbility.CorpseEater)) return;
        if (unit.Health >= unit.MaxHealth) return;
        if (fr.Tick < abilities.CorpseEatReadyTick) return;
        if (unit.Statuses.BlocksAttack) return;
        if (unit.Attack.ExecuteTick > 0 || unit.Attack.RecoveryTick > fr.Tick) return;

        var eater = abilities.ParamsFor(UnitAbility.CorpseEater, config);
        var range = eater.corpseEatRange + config.movementCenter.x + CorpseInteractionUtility.TouchTolerance;
        if (!CorpseUtility.TryFindNearest(fr, unit.Position, range, null, out var corpse)) return;
        if (!CorpseUtility.TakePart(fr, corpse, null, out var eaten)) return;

        SimLog.Log(LogCategory.Ability,
            $"Пожиратель трупов {SimLog.Name(unit)} поглощает труп ({eaten.Team}) из Corpse#{corpse.Id}, осталось {corpse.Members.Count}");

        HealUtility.Heal(fr, unit, Mathf.Max(1, Mathf.RoundToInt(unit.MaxHealth * eater.corpseEatHeal)));

        var busyTicks = Mathf.Max(1, SpellUtility.SecondsToTicks(eater.corpseEatCooldown));
        abilities.CorpseEatReadyTick = fr.Tick + busyTicks;
        // Поглощение занимает время атаки: юнит стоит и не атакует
        unit.Attack.RecoveryTick = fr.Tick + busyTicks;

        s.Events.Publish(new UnitEvent.CorpseConsumed(unit.Id, corpse.Id));
    }

    /** Вдохновлённый: убийца получает одну из способностей жертвы, которой у него ещё нет. */
    private void ProcessKills(Frame fr) {
        for (var i = 0; i < _kills.Count; i++) {
            var kill = _kills[i];
            if (!fr.TryGetUnit(kill.KillerId, out var killer, out var killerConfig) || !killer.IsAlive) continue;
            if (!killer.Abilities.Has(UnitAbility.Inspired)) continue;
            if (!fr.TryGetUnit(kill.VictimId, out var victim, out var victimConfig) || victimConfig == null) continue;
            if (victim.Team == killer.Team && !victim.CharmedByStatus && !killer.CharmedByStatus) continue;

            Inspire(fr, killer, killerConfig, victim, victimConfig);
        }

        _kills.Clear();
    }

    private void Inspire(Frame fr, UnitState killer, UnitConfig killerConfig, UnitState victim, UnitConfig victimConfig) {
        var stealable = victim.Abilities.Flags & ~killer.Abilities.Flags & ~UnitAbility.Inspired;

        _candidateConfigs.Clear();
        AddCandidateConfigs(victimConfig.abilityConfigs, killer, killerConfig);
        AddCandidateConfigs(victim.Abilities.ExtraConfigs, killer, killerConfig);

        var flagCount = 0;
        for (var bit = 1; bit != 0 && bit <= (int)stealable; bit <<= 1) {
            if (((int)stealable & bit) != 0) flagCount++;
        }

        var total = flagCount + _candidateConfigs.Count;
        if (total == 0) {
            SimLog.Log(LogCategory.Ability,
                $"Вдохновлённый {SimLog.Name(killer)} убил {SimLog.Name(victim)}, но забирать нечего");
            return;
        }

        var pick = SimRandom.Range(fr.Tick, killer.Id, RandomSalt.Inspired, total);
        if (pick >= flagCount) {
            var stolen = _candidateConfigs[pick - flagCount];
            killer.Abilities.ExtraConfigs.Add(stolen);
            SimLog.Log(LogCategory.Ability,
                $"Вдохновлённый {SimLog.Name(killer)} забирает у {SimLog.Name(victim)} способность {stolen.name}");
            return;
        }

        for (var bit = 1; bit != 0 && bit <= (int)stealable; bit <<= 1) {
            if (((int)stealable & bit) == 0) continue;
            if (pick-- != 0) continue;

            var ability = (UnitAbility)bit;
            killer.Abilities.Grant(ability, victim.Abilities.ParamsFor(ability, victimConfig), fr.Tick);
            SimLog.Log(LogCategory.Ability,
                $"Вдохновлённый {SimLog.Name(killer)} забирает у {SimLog.Name(victim)} способность {ability}");
            return;
        }
    }

    private void AddCandidateConfigs(IReadOnlyList<AbilityConfig> configs, UnitState killer, UnitConfig killerConfig) {
        if (configs == null) return;

        for (var i = 0; i < configs.Count; i++) {
            var config = configs[i];
            if (config == null || _candidateConfigs.Contains(config)) continue;
            if (killer.Abilities.ExtraConfigs.Contains(config)) continue;
            if (killerConfig.abilityConfigs != null && System.Array.IndexOf(killerConfig.abilityConfigs, config) >= 0) {
                continue;
            }

            _candidateConfigs.Add(config);
        }
    }

    private static Team OriginalTeam(UnitState unit) {
        return unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
    }
}
