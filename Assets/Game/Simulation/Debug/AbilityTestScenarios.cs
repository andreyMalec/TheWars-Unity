using System.Collections.Generic;
using UnityEngine;

/**
 * Тестовые сценарии для проверки статусов и способностей. Юниты берутся из сгенерированных
 * ассетов (Assets/Game/Configs/Generated, имена "U ..."). Используются автотестами и дебаг-меню (F1).
 * Колонки 0..5; ряды: Left - 5..9 (5 - передний), Right - 0..4 (4 - передний).
 */
// Сценарии запускаются из F1 -> Тестовый сценарий и из AbilityScenarioTests
public static class AbilityTestScenarios {
    public readonly struct Placement {
        public readonly string Unit;
        public readonly Team Team;
        public readonly int Column;
        public readonly int Row;

        public Placement(string unit, Team team, int column, int row) {
            Unit = unit;
            Team = team;
            Column = column;
            Row = row;
        }
    }

    public sealed class Scenario {
        public readonly string Name;
        public readonly string Description;
        public readonly Placement[] Units;

        public Scenario(string name, string description, params Placement[] units) {
            Name = name;
            Description = description;
            Units = units;
        }
    }

    private static Placement L(string unit, int column, int row = 5) => new(unit, Team.Left, column, row);
    private static Placement R(string unit, int column, int row = 4) => new(unit, Team.Right, column, row);

    public static readonly Scenario[] All = {
        new("Ambush vs Parry", "Первая атака Засады - крит и не парируется",
            L("U Ambush", 2), R("U Parry", 2)),
        new("Spiky vs Spiky", "Обратный урон не отражается повторно",
            L("U Spiky", 2), R("U Spiky", 2)),
        new("Frozen + Hunter shatter", "Удар Охотника (+50%) раскалывает лёд",
            L("U Hit Frozen", 2), L("U Hunter", 3), R("U Dummy", 2)),
        new("Burning spreads on Oil", "Горение перекидывается на соседей с тегом Oil",
            L("U Hit Burning", 2), R("U Dummy Oil", 1), R("U Dummy Oil", 2), R("U Dummy Oil", 3)),
        new("Poison cloud on death", "Отравленный оставляет ядовитую область",
            L("U Hit Poisoned", 2), L("U Dummy", 3), R("U Dummy", 2), R("U Dummy", 3)),
        new("Carapace cleanses", "Панцирь сбрасывает кровотечение и отравление",
            L("U Hit Bleed", 2), L("U Hit Poisoned", 3), R("U Carapace", 2)),
        new("Break vs Shielded", "Сломленный отключает способность (щит/триггер)",
            L("U Hit Break", 2), L("U Archer", 3, 6), R("U Shielded", 2), R("U Tricky", 3)),
        new("Inspired steals", "Вдохновлённый забирает способность убитого",
            L("U Inspired", 2), R("U Shielded", 2), R("U Tricky", 3, 3)),
        new("Corpse eater", "Пожиратель трупов лечится трупами",
            L("U CorpseEater", 2), L("U Hunter", 2, 6), R("U Dummy", 2)),
        new("Resurrecter", "Воскрешатель поднимает павшего союзника; враг видит появление",
            L("U Dummy", 2), L("U Resurrecter", 3, 6), R("U KillThreshold", 2), R("U Dummy", 3), R("U EnemyAppeared", 4)),
        new("Corpse priority", "Пожиратель, Мародёр и Воскрешатель бросают бой и идут к ближайшему трупу",
            L("U Dummy", 1), L("U CorpseEater", 2), L("U Marauder", 3), L("U Resurrecter", 2, 7),
            R("U KillThreshold", 1), R("U Dummy", 2), R("U Dummy", 3), R("U Dummy", 4)),
        new("Legion", "Легионеры усиливают друг друга",
            L("U Legionnaire", 1), L("U Legionnaire", 2), L("U Legionnaire", 3), R("U Dummy", 2), R("U Dummy", 3)),
        new("Executioner + Chaotic + HeavyHitter", "Добивание, хаотичный урон, накопление крита",
            L("U Executioner", 2), L("U Chaotic", 3), L("U HeavyHitter", 1), R("U Dummy", 2), R("U Dummy", 3)),
        new("Linked + Vulnerable + DyingStrike", "Связь делит урон, уязвимость усиливает, предсмертный удар",
            L("U Linker", 2), L("U Hit Vulnerable", 3), L("U Dummy", 1),
            R("U Dummy", 2), R("U DyingStrike", 3), R("U Dummy", 1)),
        new("Sleep + DOT", "Периодический урон не будит, удар будит",
            L("U Hit Sleep", 2), L("U Hit DOT", 3), R("U Dummy", 2)),
        new("Fear + Bleed", "Испуганный бежит и истекает кровью",
            L("U Hit Fear", 2), L("U Hit Bleed", 3), R("U Dummy", 2)),
        new("Charm", "Очарованный переходит на другую сторону",
            L("U Hit Charm", 2), R("U Dummy", 2), R("U Dummy", 3)),
        new("Confusion", "Замешательство: атака случайного врага",
            L("U Hit Confusion", 2), L("U Dummy", 1), L("U Dummy", 3), R("U Dummy", 2)),
        new("Control basics", "Оглушение, замедление, метка, стат-модификатор",
            L("U Hit Stun", 2), L("U Hit Slow", 3), L("U Hit Marked", 1), R("U Dummy", 2), R("U Dummy", 3)),
        new("Status triggers", "Особое тело, Хитрый, Берсерк, Непробиваемый",
            L("U Tricky", 2), L("U Berserk", 3), L("U Archer", 4, 6),
            R("U SpecialBody", 2), R("U KillThreshold", 3), R("U Impenetrable", 4)),
        new("Rage + Marauder", "Ярость после смерти союзника, Мародёр на трупах",
            L("U Dummy", 2), L("U Rage", 2, 6), L("U Marauder", 3, 6), R("U KillThreshold", 2), R("U Dummy", 3), R("U Dummy", 1)),
        new("Event triggers", "Заклинатель, столкновение, смена цели, порог убийств, появление трупа",
            L("U Caster", 1), L("U Collision", 2), L("U TargetChange", 3), L("U KillThreshold", 4), L("U CorpseAppeared", 0),
            R("U Dummy", 1), R("U Dummy", 2), R("U Dummy", 3), R("U Dummy", 4)),
        new("Condition triggers", "Одиночка, численное превосходство, союзник рядом",
            L("U Alone", 2), R("U Superiority", 2), R("U AllyPassing", 3), R("U Dummy", 1)),
        new("Defender + Flying + Invisible", "Провокация, летающий, невидимка",
            L("U Dummy", 2), L("U Archer", 3, 6), L("U Invisible", 1), R("U Flying", 2), R("U Defender", 3)),
        new("Evasive vs Archers", "Уклонение от снарядов",
            L("U Archer", 2, 6), L("U Archer", 3, 6), R("U Evasive", 2)),
    };

    public static Scenario Find(string name) {
        for (var i = 0; i < All.Length; i++) {
            if (All[i].Name == name) return All[i];
        }

        return null;
    }

    /**
     * Очищает поле от юнитов, выставляет юнитов сценария и запускает бой.
     * Работает только в фазе закупки. Возвращает список ненайденных ассетов юнитов.
     */
    public static List<string> Start(Simulation s, ConfigDatabase db, Scenario scenario) {
        var missing = new List<string>();
        var fr = s.Frame;
        if (!fr.IsBuyPhase) {
            missing.Add("(не фаза закупки)");
            return missing;
        }

        // Чистое поле: без юнитов, трупов и спеллов от прошлого боя
        var ids = new List<int>(fr.Units.Keys);
        for (var i = 0; i < ids.Count; i++) fr.RemoveUnit(ids[i]);

        ids = new List<int>(fr.Corpses.Keys);
        for (var i = 0; i < ids.Count; i++) fr.RemoveCorpse(ids[i]);

        ids = new List<int>(fr.Spells.Keys);
        for (var i = 0; i < ids.Count; i++) fr.RemoveSpell(ids[i]);

        s.AiAutoPlay = false;
        SimLog.Log(LogCategory.Phase, $"=== Сценарий: {scenario.Name} - {scenario.Description} ===");

        for (var i = 0; i < scenario.Units.Length; i++) {
            var placement = scenario.Units[i];
            var config = db.FindByName<UnitConfig>(placement.Unit);
            if (config == null) {
                missing.Add(placement.Unit);
                continue;
            }

            var cell = new GridCoord(placement.Column, placement.Row);
            if (!UnitDeployUtility.CanDeploy(fr, placement.Team, cell) &&
                !UnitDeployUtility.TryFindFirstFreeCell(fr, placement.Team, out cell)) {
                missing.Add(placement.Unit + " (нет клетки)");
                continue;
            }

            var unit = UnitDeployUtility.CreateUnit(fr, placement.Team, config, cell);
            fr.AddUnit(unit);
            SimLog.Log(LogCategory.Phase, $"Сценарий: {SimLog.Name(unit)} на {cell}");
        }

        if (missing.Count > 0) {
            Debug.LogWarning($"[Scenario] {scenario.Name}: не найдены юниты: {string.Join(", ", missing)}. Запустите Tools/TheWars/Generate Ability Test Assets");
        }

        s.StartBattleRequests.Enqueue(new StartBattleRequest { Team = Team.Left });
        return missing;
    }
}

/** Отладка: запустить тестовый сценарий (только в фазе закупки). */
public sealed class DebugScenarioCommand : ICommand {
    private readonly ConfigDatabase _db;
    private readonly string _scenario;

    public DebugScenarioCommand(ConfigDatabase db, string scenario) {
        _db = db;
        _scenario = scenario;
    }

    public void Execute(Simulation simulation) {
        var scenario = AbilityTestScenarios.Find(_scenario);
        if (scenario == null) return;
        AbilityTestScenarios.Start(simulation, _db, scenario);
    }
}
