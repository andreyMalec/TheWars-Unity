using System;
using UnityEngine;
using UnityEngine.UI;

/**
 * Кнопки верхнего уровня (улучшение базы, спец. оружие, начало боя) и отправка ввода в симуляцию.
 * Старое меню действий заменено интерфейсом внутри зданий (BuildingDialogView): кнопки меню скрываются.
 */
public class PlayerInputController : MonoBehaviour {
    [SerializeField] private Button upgradeBaseButton;
    [SerializeField] private Button specialWeaponButton;
    [Tooltip("Кнопки старого меню: больше не используются и скрываются")]
    [SerializeField] private Button[] actionButtons;
    [SerializeField] private Button backButton;
    [SerializeField] private Button startBattlePhaseButton;

    public event Action<bool> OnBuyPhaseChanged;

    private PlayerInputListener _listener;
    private bool _buyPhaseEnabled = true;

    public bool BuyPhaseEnabled => _buyPhaseEnabled;

    public void SetBuyPhaseEnabled(bool enabled) {
        if (_buyPhaseEnabled == enabled) return;
        _buyPhaseEnabled = enabled;
        OnBuyPhaseChanged?.Invoke(enabled);
    }

    public void Initialize(PlayerInputListener listener) {
        _listener = listener;
    }

    private void Awake() {
        HideLegacyMenu();
    }

    private void HideLegacyMenu() {
        if (actionButtons != null) {
            foreach (var button in actionButtons) {
                if (button != null) button.gameObject.SetActive(false);
            }
        }

        if (backButton != null) backButton.gameObject.SetActive(false);
    }

    private void OnEnable() {
        upgradeBaseButton.onClick.AddListener(() => SendInput(new PlayerInput.UpgradeBase()));
        specialWeaponButton.onClick.AddListener(() => SendInput(new PlayerInput.SpecialWeapon()));
        startBattlePhaseButton.onClick.AddListener(() => SendInput(new PlayerInput.StartBattle()));
    }

    private void OnDisable() {
        upgradeBaseButton.onClick.RemoveAllListeners();
        specialWeaponButton.onClick.RemoveAllListeners();
        startBattlePhaseButton.onClick.RemoveAllListeners();
    }

    /** Ввод из интерфейса зданий, руки и перетаскивания юнитов. */
    public void SendInput(PlayerInput playerInput) {
        _listener?.OnPlayerInput(playerInput);
    }
}

public interface PlayerInputListener {
    void OnPlayerInput(PlayerInput input);
}
