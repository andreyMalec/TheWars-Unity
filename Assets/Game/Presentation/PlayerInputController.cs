using System;
using UnityEngine;
using UnityEngine.UI;

public class PlayerInputController : MonoBehaviour {
    [SerializeField] private Button upgradeBaseButton;
    [SerializeField] private Button specialWeaponButton;
    [SerializeField] private Button[] actionButtons;
    [SerializeField] private Button backButton;
    [SerializeField] private Button startBattlePhaseButton;

    public event Action<MenuState> OnMenuStateChanged;

    private MenuState _menu = MenuState.Main;
    public MenuState Menu {
        get => _menu;
        private set {
            _menu = value;
            OnMenuStateChanged?.Invoke(_menu);
        }
    }

    private PlayerInputListener _listener;
    private int _turretIndex;
    private bool _buyPhaseEnabled = true;

    public bool BuyPhaseEnabled => _buyPhaseEnabled;

    public void SetBuyPhaseEnabled(bool enabled) {
        _buyPhaseEnabled = enabled;
        OnMenuStateChanged?.Invoke(_menu);
    }

    public void ForceMenu(MenuState menu) {
        if (_menu == menu) return;
        _menu = menu;
        OnMenuStateChanged?.Invoke(_menu);
    }

    public enum MenuState {
        Main,
        SpawnUnit,
        BuyTurret,
        BuildTurret,
        DestroyTurret
    }

    public void Initialize(PlayerInputListener listener) {
        _listener = listener;
    }

    private void OnEnable() {
        upgradeBaseButton.onClick.AddListener(() => HandleInput(new PlayerInput.UpgradeBase()));
        specialWeaponButton.onClick.AddListener(() => HandleInput(new PlayerInput.SpecialWeapon()));
        startBattlePhaseButton.onClick.AddListener(() => HandleInput(new PlayerInput.StartBattle()));
        for (int i = 0; i < actionButtons.Length; i++) {
            int index = i; // Capture the current index
            actionButtons[i].onClick.AddListener(() => HandleAction(index));
        }

        backButton.onClick.AddListener(HandleBack);
    }

    private void OnDisable() {
        upgradeBaseButton.onClick.RemoveAllListeners();
        specialWeaponButton.onClick.RemoveAllListeners();
        startBattlePhaseButton.onClick.RemoveAllListeners();
        foreach (var button in actionButtons) {
            button.onClick.RemoveAllListeners();
        }

        backButton.onClick.RemoveAllListeners();
    }

    private void HandleBack() {
        if (Menu == MenuState.BuildTurret) {
            Menu = MenuState.BuyTurret;
        } else {
            Menu = MenuState.Main;
        }
    }

    private void HandleAction(int buttonIndex) {
        if (!_buyPhaseEnabled && Menu != MenuState.Main) return;
        switch (Menu) {
            case MenuState.Main:
                switch (buttonIndex) {
                    case 0:
                        if (_buyPhaseEnabled) Menu = MenuState.SpawnUnit;
                        break;
                    case 1:
                        if (_buyPhaseEnabled) HandleInput(new PlayerInput.BuySlot());
                        break;
                    case 2:
                        if (_buyPhaseEnabled) Menu = MenuState.BuyTurret;
                        break;
                    case 3:
                        if (_buyPhaseEnabled) Menu = MenuState.DestroyTurret;
                        break;
                }

                break;
            case MenuState.SpawnUnit:
                HandleInput(new PlayerInput.BuyUnit(buttonIndex));
                break;
            case MenuState.BuyTurret:
                _turretIndex = buttonIndex;
                Menu = MenuState.BuildTurret;
                break;
            case MenuState.BuildTurret:
                HandleInput(new PlayerInput.BuildTurret(_turretIndex, buttonIndex));
                Menu = MenuState.Main;
                break;
            case MenuState.DestroyTurret:
                HandleInput(new PlayerInput.DestroyTurret(buttonIndex));
                Menu = MenuState.Main;
                break;
        }
    }

    /** Ввод не из кнопок меню (перетаскивание карточек и юнитов). */
    public void SendInput(PlayerInput playerInput) {
        HandleInput(playerInput);
    }

    private void HandleInput(PlayerInput playerInput) {
        _listener?.OnPlayerInput(playerInput);
    }
}

public interface PlayerInputListener {
    void OnPlayerInput(PlayerInput input);
}