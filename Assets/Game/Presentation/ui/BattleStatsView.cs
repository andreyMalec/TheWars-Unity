using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/**
 * Меню статистики боя: выпадающий список показателя (нанесённый/полученный урон, урон по базе, лечение,
 * убийства, потери) и периода (последний бой, все бои, отдельный раунд). График — горизонтальные столбцы
 * по типам юнитов и турелей, суммарно по каждому типу; свои и вражеские — разным цветом.
 */
public sealed class BattleStatsView : MonoBehaviour {
    [SerializeField] private Vector2 referenceResolution = new Vector2(800f, 600f);
    [SerializeField] private int canvasSortingOrder = 25;
    [SerializeField] private int maxRows = 14;

    private static readonly (BattleStat stat, string name)[] Metrics = {
        (BattleStat.DamageDealt, "Нанесённый урон"),
        (BattleStat.DamageTaken, "Полученный урон"),
        (BattleStat.BaseDamage, "Урон по базе"),
        (BattleStat.HealingDone, "Лечение (сделано)"),
        (BattleStat.HealingReceived, "Лечение (получено)"),
        (BattleStat.Kills, "Убийства"),
        (BattleStat.Deaths, "Потери"),
    };

    private static readonly Color OwnColor = new Color(0.35f, 0.65f, 1f, 1f);
    private static readonly Color EnemyColor = new Color(1f, 0.4f, 0.35f, 1f);

    private Simulation _simulation;
    private RectTransform _panel;
    private TMP_Dropdown _metric;
    private TMP_Dropdown _scope;
    private Transform _chart;
    private TextMeshProUGUI _summary;
    private readonly List<int> _scopeRounds = new();
    private int _shownVersion = -1;
    private int _shownMetric = -1;
    private int _shownScope = -1;
    private int _shownRounds = -1;

    private Frame Frame => _simulation.Frame;

    public void Initialize(Simulation simulation) {
        _simulation = simulation;
        Build();
        _panel.gameObject.SetActive(false);
    }

    private void Build() {
        var canvas = UiKit.OverlayCanvas("BattleStatsCanvas", transform, canvasSortingOrder, referenceResolution);

        var toggle = UiKit.Button(canvas.transform, "Статистика", Toggle, UiKit.ButtonColor, 90f, 24f);
        var toggleRect = (RectTransform)toggle.transform;
        toggleRect.anchorMin = toggleRect.anchorMax = Vector2.zero;
        toggleRect.pivot = Vector2.zero;
        toggleRect.anchoredPosition = new Vector2(8f, 8f);
        toggleRect.sizeDelta = new Vector2(90f, 24f);

        var column = UiKit.Column(canvas.transform, 6f, 8, UiKit.PanelColor);
        _panel = (RectTransform)column.transform;
        _panel.anchorMin = _panel.anchorMax = Vector2.zero;
        _panel.pivot = Vector2.zero;
        _panel.anchoredPosition = new Vector2(8f, 40f);
        _panel.sizeDelta = new Vector2(380f, 0f);
        var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var header = UiKit.Row(column.transform, 6f);
        UiKit.Text(header.transform, "<b>Статистика боя</b>", 14f);
        UiKit.Button(header.transform, "X", Toggle, UiKit.DangerButtonColor, 24f, 22f);

        var selectors = UiKit.Row(column.transform, 6f);
        selectors.childForceExpandWidth = true;
        _metric = Dropdown(selectors.transform, Metrics.Select(m => m.name).ToList());
        _scope = Dropdown(selectors.transform, new List<string> { "Последний бой", "Все бои" });

        _summary = UiKit.Text(column.transform, "", 11f, FontStyles.Normal, UiKit.MutedText);
        _chart = UiKit.Column(column.transform, 3f).transform;
    }

    private void Toggle() {
        var show = !_panel.gameObject.activeSelf;
        _panel.gameObject.SetActive(show);
        if (show) _shownVersion = -1;
    }

    private static TMP_Dropdown Dropdown(Transform parent, List<string> options) {
        var go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
        go.transform.SetParent(parent, false);
        var dropdown = go.GetComponent<TMP_Dropdown>();
        dropdown.ClearOptions();
        dropdown.AddOptions(options);

        go.GetComponent<Image>().color = UiKit.ButtonColor;
        // Без спрайтов стрелка рисуется белым квадратом — заменяем её текстом
        var arrow = go.transform.Find("Arrow");
        if (arrow != null && arrow.TryGetComponent<Image>(out var arrowImage)) {
            arrowImage.enabled = false;
            var font = dropdown.captionText.font;
            var glyph = font != null && font.HasCharacter('\u25BC') ? "\u25BC" : "v";
            var arrowText = UiKit.Text(arrow, glyph, 10f, FontStyles.Normal, Color.white, false);
            UiKit.Stretch((RectTransform)arrowText.transform);
            arrowText.alignment = TextAlignmentOptions.Center;
        }
        dropdown.captionText.color = Color.white;
        dropdown.captionText.fontSize = 12f;
        dropdown.itemText.fontSize = 12f;
        dropdown.itemText.color = Color.white;
        var template = dropdown.template;
        var templateImage = template.GetComponent<Image>();
        if (templateImage != null) templateImage.color = UiKit.PanelColor;
        var item = template.GetComponentInChildren<Toggle>(true);
        if (item != null && item.targetGraphic is Image itemBackground) itemBackground.color = new Color(1f, 1f, 1f, 0.08f);
        // Отметка выбранного пункта без спрайта — белый квадрат: делаем из неё узкую цветную полоску слева
        if (item != null && item.graphic is Image checkmark) {
            checkmark.color = UiKit.AccentButtonColor;
            var rect = checkmark.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(2f, 0f);
            rect.sizeDelta = new Vector2(4f, -4f);
        }
        var element = go.AddComponent<LayoutElement>();
        element.preferredHeight = 26f;
        element.minHeight = 26f;
        element.flexibleWidth = 1f;
        return dropdown;
    }

    private void Update() {
        if (_simulation == null || !_panel.gameObject.activeSelf) return;
        var stats = Frame.Stats;
        var rounds = stats.Rounds.Count();
        if (rounds != _shownRounds) {
            _shownRounds = rounds;
            RebuildScopeOptions(stats);
        }

        if (stats.Version == _shownVersion && _metric.value == _shownMetric && _scope.value == _shownScope) return;
        _shownVersion = stats.Version;
        _shownMetric = _metric.value;
        _shownScope = _scope.value;
        Redraw(stats);
    }

    /** Период: последний бой, все бои, затем каждый раунд, в котором был бой. */
    private void RebuildScopeOptions(BattleStats stats) {
        var selectedRound = _shownScope >= 2 && _shownScope - 2 < _scopeRounds.Count ? _scopeRounds[_shownScope - 2] : -1;
        _scopeRounds.Clear();
        _scopeRounds.AddRange(stats.Rounds.OrderByDescending(r => r));
        var options = new List<string> { "Последний бой", "Все бои" };
        options.AddRange(_scopeRounds.Select(r => $"Раунд {r}"));
        var value = _scope.value;
        _scope.ClearOptions();
        _scope.AddOptions(options);
        if (selectedRound > 0) value = 2 + _scopeRounds.IndexOf(selectedRound);
        _scope.SetValueWithoutNotify(Mathf.Clamp(value, 0, options.Count - 1));
        _shownScope = -1;
    }

    private int SelectedRound() {
        if (_scope.value == 1) return 0;
        if (_scope.value >= 2 && _scope.value - 2 < _scopeRounds.Count) return _scopeRounds[_scope.value - 2];
        return _scopeRounds.Count > 0 ? _scopeRounds[0] : -1;
    }

    private void Redraw(BattleStats stats) {
        UiKit.Clear(_chart);
        var metric = Metrics[Mathf.Clamp(_metric.value, 0, Metrics.Length - 1)];
        var round = SelectedRound();
        if (round < 0) {
            _summary.text = "Боёв ещё не было.";
            return;
        }

        var sums = stats.Sum(metric.stat, round);
        var local = Frame.LocalPlayerTeam();
        var own = sums.Where(p => p.Key.Item1 == local).Sum(p => p.Value);
        var enemy = sums.Where(p => p.Key.Item1 != local).Sum(p => p.Value);
        _summary.text = $"{(round == 0 ? "Все бои" : $"Раунд {round}")}: " +
                        $"<color=#{ColorUtility.ToHtmlStringRGB(OwnColor)}>свои {own}</color>  " +
                        $"<color=#{ColorUtility.ToHtmlStringRGB(EnemyColor)}>враги {enemy}</color>";

        if (sums.Count == 0) {
            UiKit.Text(_chart, "Нет данных.", 11f, FontStyles.Italic, UiKit.MutedText);
            return;
        }

        var rows = sums.OrderByDescending(p => p.Value).ThenBy(p => p.Key.Item1).Take(maxRows).ToList();
        var max = Math.Max(1L, rows[0].Value);
        foreach (var row in rows) {
            var color = row.Key.Item1 == local ? OwnColor : EnemyColor;
            BarRow(Name(row.Key.Item2), row.Value, row.Value / (float)max, color);
        }

        if (sums.Count > rows.Count) {
            UiKit.Text(_chart, $"… и ещё {sums.Count - rows.Count}", 10f, FontStyles.Italic, UiKit.MutedText);
        }
    }

    private void BarRow(string label, long value, float fraction, Color color) {
        var row = UiKit.Row(_chart, 6f);
        var name = UiKit.Text(row.transform, label, 11f, FontStyles.Normal, color, false);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        var nameElement = name.gameObject.AddComponent<LayoutElement>();
        nameElement.preferredWidth = 110f;
        nameElement.minWidth = 110f;

        // Дорожка столбца фиксированной ширины, внутри — заливка по доле от максимума
        const float trackWidth = 180f;
        var track = UiKit.Rect("Track", row.transform);
        var trackElement = track.gameObject.AddComponent<LayoutElement>();
        trackElement.preferredWidth = trackWidth;
        trackElement.minWidth = trackWidth;
        trackElement.preferredHeight = 14f;
        var trackImage = track.gameObject.AddComponent<Image>();
        trackImage.color = new Color(1f, 1f, 1f, 0.06f);
        trackImage.raycastTarget = false;

        var bar = UiKit.Rect("Bar", track);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        bar.offsetMin = Vector2.zero;
        bar.offsetMax = Vector2.zero;
        var barImage = bar.gameObject.AddComponent<Image>();
        barImage.color = color;
        barImage.raycastTarget = false;

        UiKit.Text(row.transform, value.ToString(), 11f, FontStyles.Normal, Color.white, false);
    }

    private string Name(ConfigId id) {
        var unit = Frame.FindConfig<UnitConfig>(id);
        if (unit != null) return unit.Name;
        var turret = Frame.FindConfig<TurretConfig>(id);
        return turret != null ? $"Башня: {turret.Name}" : "?";
    }
}
