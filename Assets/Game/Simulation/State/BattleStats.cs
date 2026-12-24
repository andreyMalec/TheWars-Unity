using System.Collections.Generic;

/** Показатель статистики боя (по типу юнита/турели и команде). */
public enum BattleStat {
    DamageDealt,
    DamageTaken,
    BaseDamage,
    HealingDone,
    HealingReceived,
    Kills,
    Deaths,
}

/**
 * Статистика боёв: по раундам, для каждой пары (команда, конфиг юнита/турели) — суммы показателей.
 * Только счётчики, на ход симуляции не влияет. Учитывается фактическое изменение здоровья
 * (урон сверх остатка здоровья и лечение сверх максимума не считаются).
 */
public sealed class BattleStats {
    public static readonly int StatCount = System.Enum.GetValues(typeof(BattleStat)).Length;

    private readonly Dictionary<int, Dictionary<(Team, ConfigId), long[]>> _rounds = new();

    public IEnumerable<int> Rounds => _rounds.Keys;
    public int Version { get; private set; }

    public void Add(int round, Team team, ConfigId config, BattleStat stat, int amount) {
        if (amount <= 0 || config.Value == 0) return;
        if (!_rounds.TryGetValue(round, out var entries)) {
            entries = new Dictionary<(Team, ConfigId), long[]>();
            _rounds[round] = entries;
        }

        if (!entries.TryGetValue((team, config), out var values)) {
            values = new long[StatCount];
            entries[(team, config)] = values;
        }

        values[(int)stat] += amount;
        Version++;
    }

    /** Суммы показателя по (команда, конфиг): за раунд или за все раунды (round <= 0). */
    public Dictionary<(Team, ConfigId), long> Sum(BattleStat stat, int round) {
        var result = new Dictionary<(Team, ConfigId), long>();
        foreach (var pair in _rounds) {
            if (round > 0 && pair.Key != round) continue;
            foreach (var entry in pair.Value) {
                var value = entry.Value[(int)stat];
                if (value == 0) continue;
                result.TryGetValue(entry.Key, out var sum);
                result[entry.Key] = sum + value;
            }
        }

        return result;
    }
}

/** Запись статистики боя: источник урона/лечения сводится к конфигу юнита или турели и его команде. */
public static class BattleStatsUtility {
    /** Команда и конфиг сущности-источника (юнит — исходная команда при очаровании, турель). */
    public static bool TryResolve(Frame fr, int entityId, out Team team, out ConfigId config) {
        team = default;
        config = default;
        if (entityId == 0) return false;
        if (fr.Units.TryGetValue(entityId, out var unit)) {
            team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
            config = unit.ConfigId;
            return true;
        }

        if (fr.Turrets.TryGetValue(entityId, out var turret)) {
            team = turret.Team;
            config = turret.ConfigId;
            return true;
        }

        return false;
    }

    public static void Record(Frame fr, int entityId, BattleStat stat, int amount) {
        if (amount <= 0) return;
        if (TryResolve(fr, entityId, out var team, out var config)) fr.Stats.Add(fr.Round, team, config, stat, amount);
    }

    public static void Damage(Frame fr, UnitState target, int sourceEntityId, int amount) {
        if (amount <= 0) return;
        Record(fr, target.Id, BattleStat.DamageTaken, amount);
        Record(fr, sourceEntityId, BattleStat.DamageDealt, amount);
    }

    public static void Heal(Frame fr, UnitState target, int sourceEntityId, int amount) {
        if (amount <= 0) return;
        Record(fr, target.Id, BattleStat.HealingReceived, amount);
        Record(fr, sourceEntityId != 0 ? sourceEntityId : target.Id, BattleStat.HealingDone, amount);
    }
}
