using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/**
 * Строит таблицу контр (CounterMatrix): для каждой пары юнитов магазина одной или соседних эпох
 * проводит бой групп равной стоимости (на обеих сторонах поля, результат усредняется) и записывает,
 * какая доля стоимости уцелела у каждой стороны. Score = доля A - доля B.
 */
public static class CounterMatrixGenerator {
    private const string DatabasePath = "Assets/Config Database.asset";
    private const string AssetPath = "Assets/Game/Configs/Counter Matrix.asset";
    private const string MarkdownPath = "Assets/Game/Configs/Counter Matrix.md";
    // Бюджет группы — столько юнитов более дорогого из пары
    private const int GroupSize = 5;
    private const int MaxUnits = 10;
    private const int MaxBattleSeconds = 40;

    [MenuItem("TheWars/Build Counter Matrix")]
    public static void BuildFromMenu() {
        Debug.Log("[CounterMatrix] " + Build());
    }

    public static string Build() {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        db.RebuildCache(false);
        var epochs = db.Epoches.ToList();
        var units = db.All<UnitConfig>().Where(u => u.epoch != null && !u.summonOnly)
            .OrderBy(u => epochs.IndexOf(u.epoch)).ThenBy(u => u.entityType).ToList();

        var logEnabled = Debug.unityLogger.logEnabled;
        Debug.unityLogger.logEnabled = false;
        var entries = new List<CounterMatrix.Entry>();
        var report = new StringBuilder();
        try {
            for (var i = 0; i < units.Count; i++) {
                for (var j = i + 1; j < units.Count; j++) {
                    var a = units[i];
                    var b = units[j];
                    if (Mathf.Abs(epochs.IndexOf(a.epoch) - epochs.IndexOf(b.epoch)) > 1) continue;
                    // Обе стороны поля: убираем перекос от порядка обработки
                    var score = (Fight(db, a, b) - Fight(db, b, a)) * 0.5f;
                    entries.Add(new CounterMatrix.Entry { attacker = a, defender = b, score = score });
                    report.AppendLine($"{a.name} vs {b.name}: {score:+0.00;-0.00}");
                }
            }
        } finally {
            Debug.unityLogger.logEnabled = logEnabled;
            db.RebuildCache();
        }

        var matrix = AssetDatabase.LoadAssetAtPath<CounterMatrix>(AssetPath);
        if (matrix == null) {
            matrix = ScriptableObject.CreateInstance<CounterMatrix>();
            AssetDatabase.CreateAsset(matrix, AssetPath);
        }

        Undo.RecordObject(matrix, "Build Counter Matrix");
        matrix.entries = entries;
        matrix.Build();
        EditorUtility.SetDirty(matrix);

        var serialized = new SerializedObject(db);
        serialized.FindProperty("world.counterMatrix").objectReferenceValue = matrix;
        serialized.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        ClaudeAutomation.Write("counters.txt", report.ToString());
        System.IO.File.WriteAllText(MarkdownPath, Markdown(matrix, units, epochs), new UTF8Encoding(false));
        AssetDatabase.ImportAsset(MarkdownPath);
        return $"пар: {entries.Count}, таблица: {MarkdownPath}";
    }

    /**
     * Таблица контр в Markdown: для каждой эпохи — матрица её юнитов против юнитов этой и соседних эпох
     * (строка против столбца), затем для каждого юнита — кого он контрит и кто контрит его.
     */
    private static string Markdown(CounterMatrix matrix, List<UnitConfig> units, List<Epoch> epochs) {
        string Name(UnitConfig u) => $"{u.Name} (E{epochs.IndexOf(u.epoch) + 1})";
        string Cell(float score) {
            var text = score.ToString("+0.00;-0.00;0.00", System.Globalization.CultureInfo.InvariantCulture);
            return score >= 0.5f ? $"**{text}**" : score <= -0.5f ? $"_{text}_" : text;
        }

        var md = new StringBuilder();
        md.AppendLine("# Таблица контрпиков");
        md.AppendLine();
        md.AppendLine($"Сгенерировано: {System.DateTime.Now:yyyy-MM-dd HH:mm}, меню TheWars → Build Counter Matrix.");
        md.AppendLine();
        md.AppendLine($"Бой групп равной стоимости (бюджет — {GroupSize} юнитов более дорогого из пары, не больше {MaxUnits} юнитов), " +
                      "на обеих сторонах поля, результат усреднён. Счёт строки против столбца: доля уцелевшего здоровья строки " +
                      "минус доля уцелевшего здоровья столбца, от **+1** (строка побеждает без потерь) до _-1_ (строка проигрывает всухую). " +
                      "Жирным — уверенная победа (≥ +0.5), курсивом — уверенное поражение (≤ -0.5), " +
                      "Без бонусов зданий; поддержка в смешанной армии не учитывается.");
        md.AppendLine();

        var epochIndices = units.Select(u => epochs.IndexOf(u.epoch)).Distinct().OrderBy(e => e).ToList();
        foreach (var epoch in epochIndices) {
            var rows = units.Where(u => epochs.IndexOf(u.epoch) == epoch).ToList();
            var columns = units.Where(u => Mathf.Abs(epochs.IndexOf(u.epoch) - epoch) <= 1).ToList();
            md.AppendLine($"## Эпоха {epoch + 1}: {epochs[epoch].Name}");
            md.AppendLine();
            md.Append("| Юнит |");
            foreach (var column in columns) md.Append($" {Name(column)} |");
            md.AppendLine();
            md.Append("|---|");
            foreach (var _ in columns) md.Append("---:|");
            md.AppendLine();
            foreach (var row in rows) {
                md.Append($"| **{Name(row)}** |");
                foreach (var column in columns) {
                    md.Append(row == column ? " — |" : $" {Cell(matrix.Score(row, column))} |");
                }

                md.AppendLine();
            }

            md.AppendLine();
        }

        md.AppendLine("## Контры по юнитам");
        md.AppendLine();
        md.AppendLine("| Юнит | Контрит (≥ +0.5) | Контрится (≤ -0.5) | Средний счёт |");
        md.AppendLine("|---|---|---|---:|");
        foreach (var unit in units) {
            var rivals = units.Where(o => o != unit && Mathf.Abs(epochs.IndexOf(o.epoch) - epochs.IndexOf(unit.epoch)) <= 1).ToList();
            var scores = rivals.Select(o => (o, s: matrix.Score(unit, o))).ToList();
            var beats = string.Join(", ", scores.Where(x => x.s >= 0.5f).OrderByDescending(x => x.s).Select(x => $"{Name(x.o)} {Cell(x.s)}"));
            var losesTo = string.Join(", ", scores.Where(x => x.s <= -0.5f).OrderBy(x => x.s).Select(x => $"{Name(x.o)} {Cell(x.s)}"));
            var average = scores.Count > 0 ? scores.Average(x => x.s) : 0f;
            md.AppendLine($"| **{Name(unit)}** | {(beats.Length > 0 ? beats : "—")} | {(losesTo.Length > 0 ? losesTo : "—")} | {Cell(average)} |");
        }

        return md.ToString();
    }

    /** Бой группы left (Team.Left) против right: доля уцелевшей стоимости left минус доля right. */
    /** Трассировка одного боя (для отладки баланса): позиции, здоровье и цели юнитов раз в полсекунды. */
    public static string Trace(string leftName, string rightName) {
        var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
        db.RebuildCache(false);
        var left = db.FindByName<UnitConfig>(leftName);
        var right = db.FindByName<UnitConfig>(rightName);
        if (left == null || right == null) return $"не найден юнит: {leftName} / {rightName}";
        var trace = new StringBuilder();
        var logEnabled = Debug.unityLogger.logEnabled;
        Debug.unityLogger.logEnabled = false;
        try {
            var score = Fight(db, left, right, trace);
            trace.Insert(0, $"{left.name} (Left) vs {right.name} (Right): {score:+0.00;-0.00}\n");
        } finally {
            Debug.unityLogger.logEnabled = logEnabled;
            db.RebuildCache();
        }

        return trace.ToString();
    }

    private static float Fight(ConfigDatabase db, UnitConfig left, UnitConfig right, StringBuilder trace = null) {
        var sim = new Simulation(db, Simulation.TickRate) { AiAutoPlay = false };
        SimLog.Frame = sim.Frame;
        var fr = sim.Frame;
        for (var i = 0; i < 2; i++) {
            var config = db.GetConfig<BaseConfig>(db.Epoches[0], EntityType.Type1);
            fr.AddBase(new BaseState {
                Id = fr.GenerateEntityId(), Team = (Team)i, ConfigId = config.id,
                Position = sim.Grid.GetBasePosition((Team)i, BaseBoundsUtility.GetRadius(config)),
                Health = 10000000, MaxHealth = 10000000, Epoch = db.Epoches[0], Slots = new Slot[0],
            });
        }

        var budget = GroupSize * Mathf.Max(Value(left), Value(right));
        var leftIds = Spawn(sim, Team.Left, left, Mathf.Clamp(Mathf.RoundToInt(budget / (float)Value(left)), 1, MaxUnits));
        var rightIds = Spawn(sim, Team.Right, right, Mathf.Clamp(Mathf.RoundToInt(budget / (float)Value(right)), 1, MaxUnits));

        sim.EnqueueCommand(new StartBattleCommand(Team.Left));
        for (var t = 0; t < Simulation.TickRate * MaxBattleSeconds; t++) {
            sim.Tick();
            if (trace != null && t % (Simulation.TickRate / 2) == 0) {
                trace.Append($"t={t / (float)Simulation.TickRate:0.0}s ");
                foreach (var unit in fr.Units.Values) {
                    if (!unit.IsAlive) continue;
                    trace.Append($"[{unit.Team.ToString()[0]}#{unit.Id} ({unit.Position.Flat.x:0.0},{unit.Position.Flat.y:0.0}) " +
                                 $"hp{unit.Health} tgt{unit.TargetEntityId}{(unit.Attack.IsAttacking(fr) ? " atk" : "")}{(unit.IsMoving ? " mv" : "")}] ");
                }

                trace.AppendLine();
            }

            if (Remaining(fr, leftIds) <= 0f || Remaining(fr, rightIds) <= 0f) break;
        }

        return Remaining(fr, leftIds) - Remaining(fr, rightIds);
    }

    /** Доля уцелевшего здоровья группы (0..1). */
    private static float Remaining(Frame fr, List<int> ids) {
        var health = 0f;
        foreach (var id in ids) {
            if (fr.Units.TryGetValue(id, out var unit) && unit.IsAlive && unit.MaxHealth > 0) {
                health += unit.Health / (float)unit.MaxHealth;
            }
        }

        return health / ids.Count;
    }

    private static List<int> Spawn(Simulation sim, Team team, UnitConfig config, int count) {
        var fr = sim.Frame;
        // Ближний бой — у линии фронта, стрелки — сзади
        var front = config.attackType != UnitAttackType.Ranged;
        var cells = fr.Grid.GetTeamHalfCells(team)
            .OrderBy(c => front ? AISystem.DistanceToFront(fr.Grid, c.Row, team) : -AISystem.DistanceToFront(fr.Grid, c.Row, team))
            .ThenBy(c => Mathf.Abs(c.Column * 2 - (fr.Grid.Columns - 1)))
            .ToList();
        var ids = new List<int>();
        for (var i = 0; i < count && i < cells.Count; i++) {
            var unit = UnitDeployUtility.CreateUnit(fr, team, config, cells[i]);
            fr.AddUnit(unit);
            ids.Add(unit.Id);
        }

        return ids;
    }

    private static int Value(UnitConfig config) => Mathf.Max(1, EconomyUtility.Value(ResourceUtility.PriceOf(config)));
}
