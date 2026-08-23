using System;
using UnityEngine;

public class ExpBar : ProgressBar {
    [SerializeField] private Transform upIndicator;

    private bool _hasUpgrade;
    private float _blinkTimer = 1f;

    public void Present(in BaseState state) {
        Present(state.ResourcesCollected, state.ResourcesToUpgrade);
        _hasUpgrade = state.ResourcesCollected > state.ResourcesToUpgrade;
    }

    private void Update() {
        if (_hasUpgrade) {
            _blinkTimer -= Time.deltaTime;
            if (_blinkTimer <= 0f) {
                _blinkTimer = 1f;
            }
        } else
            _blinkTimer = 1f;

        upIndicator.gameObject.SetActive(_blinkTimer < 0.5f);
    }
}