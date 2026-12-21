using System;
using NaughtyAttributes;
using UnityEngine;

public sealed class TurretView : MonoBehaviour {
    private static readonly int Fire = Animator.StringToHash("Fire");
    // Множитель скорости анимации выстрела = множитель скорости атаки турели
    private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");

    public int EntityId;
    [Expandable] public TurretConfig turretConfig;
    public AnimationClip fireAnimation;
    private Animator _animator;
    private AnimatorOverrideController _animatorController;
    private bool _animated;
    private Billboard _billboard;

    private void Awake() {
        _billboard = Billboard.Ensure(gameObject);
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null) {
            _animated = true;
            _animatorController = new AnimatorOverrideController(_animator.runtimeAnimatorController);
            _animator.runtimeAnimatorController = _animatorController;
        }
    }

    public void Bind(int entityId, TurretConfig config) {
        EntityId = entityId;
        turretConfig = config;
        name = config.name + "_" + entityId;
        if (_animated) {
            _animatorController["_Fire"] = fireAnimation;
        }
    }

    public void Present(TurretState state) {
        transform.position = state.Position.ToWorld();
        var scale = state.Team == Team.Left ? 1f : -1f;
        transform.localScale = new Vector3(1f, scale, 1f);
        // Направление прицела по земле -> угол на экране
        var angle = state.Rotation * Mathf.Deg2Rad;
        var aim = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        var from = state.Position.ToWorld();
        var to = state.Position.Offset(aim).ToWorld();
        _billboard.Roll = WorldSpace.ScreenAngle(Camera.main, from, to);
        if (_animated) _animator.SetFloat(AttackSpeed, Mathf.Max(0.05f, state.AttackSpeedMultiplier));
    }

    public void OnEvent(TurretEvent e) {
        switch (e) {
            case TurretEvent.AttackStarted attackStarted:
                if (_animated) {
                    _animator.SetTrigger(Fire);
                }

                break;
        }
    }
}