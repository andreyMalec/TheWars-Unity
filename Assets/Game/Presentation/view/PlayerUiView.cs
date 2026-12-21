using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/**
 * Верхняя панель игрока: ресурсы, прогресс эпохи, фаза и кнопка начала боя.
 * Меню действий (найм, турели, слоты) перенесено внутрь зданий базы — см. BuildingDialogView.
 */
public class PlayerUiView : MonoBehaviour {
    [SerializeField] private MenuButton upgradeBaseButton;
    [SerializeField] private MenuButton specialWeaponButton;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text epochProgressText;
    [SerializeField] private ExpBar epochProgressBar;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private Button startBattlePhaseButton;

    private ConfigDatabase _db;
    private GamePhase _phase = GamePhase.Buy;
    private float _phaseSecondsRemaining;

    private void Awake() {
    }

    public void Bind(ConfigDatabase db) {
        _db = db;
    }

    public void Present(in BaseState state) {
        moneyText.text = state.Resources.ToString();
        epochProgressText.text = state.ResourcesCollected.ToString();
        epochProgressBar.Present(state);
    }

    public void PresentPhase(GamePhase phase, float secondsRemaining) {
        _phase = phase;
        _phaseSecondsRemaining = secondsRemaining;
    }

    private void Update() {
        if (phaseText == null) return;
        var label = _phase == GamePhase.Buy ? "ЗАКУПКА" : "БОЙ";
        if (_phaseSecondsRemaining < 0f) {
            phaseText.text = label;
        } else {
            var seconds = Mathf.Max(0, Mathf.CeilToInt(_phaseSecondsRemaining));
            phaseText.text = $"{label} {seconds}";
        }

        startBattlePhaseButton.gameObject.SetActive(_phase == GamePhase.Buy);
    }
}