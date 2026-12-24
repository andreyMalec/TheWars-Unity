using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/**
 * Панель ресурсов игрока сверху: еда и ресурсы открытых эпох (и любые, что уже есть на складе),
 * с добычей за бой. Строится кодом.
 */
public sealed class ResourceBarView : MonoBehaviour {
    [SerializeField] private Vector2 referenceResolution = new Vector2(800f, 600f);
    [SerializeField] private int canvasSortingOrder = 15;
    [SerializeField] private float topOffset = 40f;

    private static readonly Color[] Colors = {
        new Color(0.95f, 0.8f, 0.45f), new Color(0.75f, 0.75f, 0.7f), new Color(0.85f, 0.55f, 0.3f),
        new Color(0.7f, 0.75f, 0.8f), new Color(0.9f, 0.9f, 0.9f), new Color(0.55f, 0.55f, 0.55f),
        new Color(0.6f, 0.5f, 0.75f), new Color(0.5f, 0.95f, 0.4f), new Color(0.4f, 0.85f, 0.95f),
    };

    private Simulation _simulation;
    private readonly List<TextMeshProUGUI> _labels = new();
    private readonly List<GameObject> _chips = new();
    private readonly List<string> _texts = new();

    public void Initialize(Simulation simulation) {
        _simulation = simulation;
        Build();
    }

    private void Build() {
        var canvas = UiKit.OverlayCanvas("ResourceBarCanvas", transform, canvasSortingOrder, referenceResolution);
        var row = UiKit.Row(canvas.transform, 4f);
        row.childAlignment = TextAnchor.MiddleCenter;
        var rect = (RectTransform)row.transform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -topOffset);
        var fitter = row.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        for (var i = 0; i < ResourceBank.Count; i++) {
            var chip = UiKit.Row(row.transform, 0f);
            chip.padding = new RectOffset(6, 6, 2, 2);
            var image = chip.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.55f);
            image.raycastTarget = false;
            var label = UiKit.Text(chip.transform, "", 12f, FontStyles.Bold, Colors[i % Colors.Length], false);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            _labels.Add(label);
            _chips.Add(chip.gameObject);
            _texts.Add(null);
            chip.gameObject.SetActive(false);
        }
    }

    private void LateUpdate() {
        if (_simulation == null) return;
        var fr = _simulation.Frame;
        if (!fr.TryFindBaseByTeam(fr.LocalPlayerTeam(), out var baseState)) return;

        for (var i = 0; i < ResourceBank.Count; i++) {
            var type = (ResourceType)i;
            var amount = baseState.Bank[type];
            var shown = amount > 0 || ResourceUtility.IsUnlocked(fr, baseState, type);
            if (_chips[i].activeSelf != shown) _chips[i].SetActive(shown);
            if (!shown) continue;

            var income = BuildingUtility.IncomeBonus(fr, baseState, type);
            if (type == ResourceType.Food) {
                var baseConfig = fr.FindConfig<BaseConfig>(baseState.ConfigId);
                if (baseConfig != null) income += baseConfig.incomePerPhase;
            }

            var name = $"{ResourceIcons.Tag(type)} {ResourceUtility.Name(type)}";
            var upkeep = type == ResourceType.Food ? UpkeepUtility.Total(fr, _simulation.World, baseState.Team) : 0;
            var text = income > 0 || upkeep > 0
                ? $"{name} {amount} <size=9>+{income}{(upkeep > 0 ? $" <color=#ff8a80>-{upkeep}</color>" : "")}</size>"
                : $"{name} {amount}";
            if (_texts[i] == text) continue;
            _texts[i] = text;
            _labels[i].text = text;
        }
    }
}
