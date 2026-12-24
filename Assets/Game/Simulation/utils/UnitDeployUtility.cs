using System.Collections.Generic;
using UnityEngine;

/**
 * Расстановка юнитов по клеткам поля и их сброс между фазами.
 * Занятость клетки определяется по HomeCell живых юнитов: в фазе закупки
 * все юниты стоят ровно на своих клетках.
 */
public static class UnitDeployUtility {
    public static bool IsCellOccupied(Frame fr, GridCoord cell, int ignoreUnitId = 0) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.Id == ignoreUnitId) continue;
            if (unit.HomeCell == cell) return true;
        }

        return false;
    }

    /** Можно ли поставить юнита команды на клетку: клетка на своей половине и свободна. */
    public static bool CanDeploy(Frame fr, Team team, GridCoord cell, int ignoreUnitId = 0) {
        return fr.Grid.IsInTeamHalf(team, cell) && !IsCellOccupied(fr, cell, ignoreUnitId);
    }

    public static bool TryFindUnitAtCell(Frame fr, Team team, GridCoord cell, out UnitState unit) {
        foreach (var pair in fr.Units) {
            var candidate = pair.Value;
            if (!candidate.IsAlive || candidate.Team != team) continue;
            if (candidate.HomeCell != cell) continue;
            unit = candidate;
            return true;
        }

        unit = null;
        return false;
    }

    /** Случайная свободная клетка: сначала домашний ряд, затем вся своя половина. */
    public static bool TryFindFreeCell(Frame fr, Team team, out GridCoord cell) {
        var freeCells = new List<GridCoord>();
        foreach (var homeCell in fr.Grid.GetHomeCells(team)) {
            if (CanDeploy(fr, team, homeCell)) freeCells.Add(homeCell);
        }

        if (freeCells.Count == 0) {
            foreach (var halfCell in fr.Grid.GetTeamHalfCells(team)) {
                if (CanDeploy(fr, team, halfCell)) freeCells.Add(halfCell);
            }
        }

        if (freeCells.Count == 0) {
            cell = default;
            return false;
        }

        cell = freeCells[Random.Range(0, freeCells.Count)];
        return true;
    }

    /** Первая свободная клетка своей половины (детерминированно, для появления юнитов в бою). */
    public static bool TryFindFirstFreeCell(Frame fr, Team team, out GridCoord cell) {
        foreach (var halfCell in fr.Grid.GetTeamHalfCells(team)) {
            if (!CanDeploy(fr, team, halfCell)) continue;
            cell = halfCell;
            return true;
        }

        cell = default;
        return false;
    }

    public static UnitState CreateUnit(Frame fr, Team team, UnitConfig config, GridCoord cell) {
        var state = new UnitState {
            Id = fr.GenerateEntityId(),
            Team = team,
            ConfigId = config.id,
            HomeCell = cell,
            IsAlive = true,
        };
        state.Tags.Set(config.tags);
        Refresh(fr, state, config);
        return state;
    }

    /**
     * Полный рефреш юнита: позиция на своей клетке, полное здоровье,
     * без статусов, модификаторов, чарма и с заново инициализированными способностями.
     */
    public static void Refresh(Frame fr, UnitState unit, UnitConfig config) {
        Refresh(fr, unit, config, false);
    }

    /**
     * keepWounds — сохранить долю здоровья (раненый остаётся раненым): после боя и при пересчёте бонусов зданий.
     * Новый юнит с поля руки выходит здоровым.
     */
    public static void Refresh(Frame fr, UnitState unit, UnitConfig config, bool keepWounds, float heal = 0f) {
        var healthRatio = unit.MaxHealth > 0 ? Mathf.Clamp01(unit.Health / (float)unit.MaxHealth) : 1f;
        healthRatio += (1f - healthRatio) * Mathf.Clamp01(heal);
        if (unit.CharmedByStatus) {
            unit.Team = unit.CharmOriginalTeam;
        }

        unit.CharmedByStatus = false;
        unit.NeedsSeparation = false;
        unit.WasFeared = false;
        unit.BlockedCorpseId = 0;
        unit.InteractionCorpseId = 0;

        unit.Position = fr.Grid.CellCenter(unit.HomeCell);
        unit.LastTargetPosition = unit.Position;
        unit.Direction = unit.Team == Team.Left ? UnitDirection.Right : UnitDirection.Left;
        unit.IsMoving = false;
        unit.KnockbackTicks = 0;
        unit.KnockbackVelocity = Vector2.zero;
        unit.TargetEntityId = 0;
        unit.Attack = new AttackState {
            RecoveryTick = fr.Tick + 1,
        };

        unit.Statuses.Clear();
        unit.Stats.ClearModifiers();
        unit.Stats.SetBase(StatType.MoveSpeed, config.speed);
        unit.Stats.SetBase(StatType.Damage, config.damage);
        unit.Stats.SetBase(StatType.AttackSpeed, 1f);
        unit.Stats.SetBase(StatType.DamageTaken, 1f);
        unit.Stats.SetBase(StatType.CritChance, config.critChance);
        unit.LastDamageSourceId = 0;
        unit.TrackedTargetId = 0;
        unit.TouchingCorpses.Clear();

        unit.MaxHealth = config.maxHealth;
        unit.Health = config.maxHealth;

        unit.Abilities.Init(config, fr.Tick);
        unit.AbilityRuntimes.Clear();

        // Улучшения казарм и бонусные здания базы
        BuildingUtility.ApplyToUnit(fr, unit, config);

        if (keepWounds && healthRatio < 1f) {
            unit.Health = Mathf.Clamp(Mathf.RoundToInt(unit.MaxHealth * healthRatio), 1, unit.MaxHealth);
        }
    }

    /**
     * Конец боя: выжившие юниты возвращаются на свои клетки. Раны сохраняются (лечит лазарет),
     * сами восстанавливается только World.afterBattleHeal недостающего здоровья.
     */
    public static void ResetUnitsAfterBattle(Simulation s, Frame fr) {
        // Воскрешённые без своей клетки живут только до конца боя
        var temporary = new List<int>();
        foreach (var pair in fr.Units) {
            if (pair.Value.Temporary) temporary.Add(pair.Key);
        }

        for (var i = 0; i < temporary.Count; i++) {
            fr.RemoveUnit(temporary[i]);
        }

        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;

            // Сообщаем о снятии статусов, чтобы представление убрало их иконки
            var statuses = unit.Statuses.Statuses;
            for (var i = 0; i < statuses.Count; i++) {
                var spec = statuses[i].Spec;
                s.Events.Publish(new UnitEvent.StatusRemoved(unit.Id, spec.Type, spec.Id));
            }

            Refresh(fr, unit, config, true, s.World.afterBattleHeal);
        }

        s.StatusHits.Clear();
    }

    /**
     * Начало боя: способности (невидимость, парирование...) и кулдаун атаки отсчитываются от старта боя,
     * а не от момента выставления юнита в фазе закупки.
     */
    public static void PrepareUnitsForBattle(Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;

            unit.Abilities.Init(config, fr.Tick);
            BuildingUtility.ApplyAbilities(fr, unit, config);
            unit.AbilityRuntimes.Clear();
            unit.TrackedTargetId = 0;
            unit.InteractionCorpseId = 0;
            unit.TouchingCorpses.Clear();
            unit.Attack = new AttackState {
                RecoveryTick = fr.Tick + 1,
            };
        }
    }
}
