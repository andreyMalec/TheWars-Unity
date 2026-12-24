using System;
using NaughtyAttributes;
using UnityEngine;

public sealed class UnitView : MonoBehaviour {
    public int EntityId;
    [Expandable] public UnitConfig unitConfig;
    public GameObject model;
    [SerializeField] private GameObject onHitPrefab;
    [SerializeField] private float healthBarYOffset = -2.1f;
    private SpriteRenderer _renderer;
    private UnitState _state;
    private UnitAnimator _animator;
    private HealthBar _healthBar;
    private StatusController _statusController;

    private void Awake() {
        _renderer = GetComponentInChildren<SpriteRenderer>();
        _animator = GetComponent<UnitAnimator>();
        _statusController = GetComponentInChildren<StatusController>();
        _healthBar = Instantiate(PrefabCollectionManager.Instance.hpProgress, HealthBarRoot.Root)
            .GetComponent<HealthBar>();
        _healthBar.UseWorldSpace(_renderer);
        model = _renderer.gameObject;
        Billboard.Ensure(gameObject);
    }

    public void Bind(int entityId, in UnitConfig config) {
        EntityId = entityId;
        unitConfig = config;
        name = unitConfig.name + "_" + entityId;
        _animator.Bind(entityId, config);
    }

    public void Present(in UnitState state) {
        _state = state;
        var scaleX = state.Team == Team.Left ? 1f : -1f;
        transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(scaleX, 1f, 1f), 0.1f);

        var height = state.Position.height + (state.Abilities.IsFlying && unitConfig != null ? unitConfig.flyingHeight : 0f);
        transform.position = state.Position.WithHeight(height).ToWorld();
        _animator.Present(state);
        _healthBar.Present(state);
        if (state.IsAlive) {
            // Смещение полоски здоровья — вдоль "вверх" экрана, как раньше в 2D
            var cam = Camera.main;
            var up = cam != null ? cam.transform.up : Vector3.up;
            _healthBar.SetWorldPosition(transform.position + up * healthBarYOffset);
        }
        _statusController.Present(state);
    }

    public void OnEvent(UnitEvent e) {
        switch (e) {
            case UnitEvent.AttackStarted attack:
                if (!_state.IsAlive) return;
                _animator.PlayAttackAnimation(attack.AttackType);

                break;
            case UnitEvent.DeathStarted:
                _animator.PlayDeathAnimation();
                break;
            case UnitEvent.DamageTaken damageTaken:
                var hit = Instantiate(onHitPrefab, damageTaken.HitPoint.ToWorld(), Quaternion.identity);
                Billboard.Ensure(hit);
                // hit.transform.SetParent(transform);
                break;
        }
        _statusController.OnEvent(e);
    }

    private void OnDestroy() {
        if (_healthBar != null)
            Destroy(_healthBar.gameObject);
    }
}