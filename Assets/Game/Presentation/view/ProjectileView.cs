using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using NaughtyAttributes;
using UnityEngine;

public sealed class ProjectileView : MonoBehaviour {
    private const float Epsilon = 0.0001f;
    private const int StuckTime = 30;

    public int EntityId;
    [SerializeField] private bool rotateTowardsTarget = true;
    [SerializeField] private bool stuckInTarget = false;
    [Expandable] public ProjectileConfig projectileConfig;

    [Header("Trajectory Gizmos")]
    [SerializeField] private bool drawTrajectory = true;

    [SerializeField] private int maxHistoryPoints = 64;
    [SerializeField] private int futureSteps = 24;
    [SerializeField] private float futureStepTime = 0.08f;

    private readonly List<Vector3> _historyPoints = new();
    private readonly List<Vector3> _futurePoints = new();
    private bool _hasState;
    private ProjectileState _state;
    private Billboard _billboard;

    private void Awake() {
        _billboard = Billboard.Ensure(gameObject);
    }

    public void Bind(int entityId, ProjectileConfig config) {
        EntityId = entityId;
        projectileConfig = config;
        name = config.name + "_" + entityId;

        _hasState = false;
        _historyPoints.Clear();
        _futurePoints.Clear();
    }

    public void OnEvent(ProjectileEvent e, [CanBeNull] GameObject target) {
        switch (e) {
            case ProjectileEvent.Hit.Unit hit:
                if (target != null && stuckInTarget && _state.HitsRemaining <= 0) {
                    var hitWorld = hit.HitPoint.ToWorld();
                    var dir = (target.transform.position - transform.position).normalized;
                    var hitPoint = hitWorld - projectileConfig.radius * dir;
                    var clone = Instantiate(gameObject, hitPoint, transform.rotation);
                    clone.transform.SetParent(target.transform, true);
                    var z = clone.transform.localPosition.z - Math.Truncate(clone.transform.localPosition.z);
                    clone.transform.localPosition = new Vector3(clone.transform.localPosition.x, clone.transform.localPosition.y, (float)z);
                    clone.GetComponent<ProjectileView>().enabled = false;
                    clone.GetComponentInChildren<TrailRenderer>().enabled = false;
                    clone.AddComponent<WaitAndDestroy>().Wait(StuckTime);
                }

                break;
            case ProjectileEvent.Hit.Ground hit:
                if (target != null && stuckInTarget) {
                    var clone = Instantiate(gameObject, target.transform, true);
                    clone.GetComponent<ProjectileView>().enabled = false;
                    clone.AddComponent<WaitAndDestroy>().Wait(StuckTime);
                }

                break;
        }
    }

    public void Present(ProjectileState state) {
        var current = state.Position.ToWorld();
        transform.position = current;

        // Направление полёта в 3D (по земле + вертикаль) переводим в угол на экране
        var velocity = state.Direction * state.Speed;
        var vertical = state.VerticalVelocity;
        var ahead = current + new Vector3(velocity.x, vertical, velocity.y) * 0.05f;
        var cam = Camera.main;
        if (rotateTowardsTarget) {
            _billboard.Roll = WorldSpace.ScreenAngle(cam, current, ahead);
        } else {
            _billboard.Roll = 0f;
            var side = WorldSpace.ScreenSideSign(cam, current, ahead);
            if (side != 0f) transform.localScale = new Vector3(side, 1f, 1f);
        }

        if (_historyPoints.Count == 0 || (current - _historyPoints[^1]).sqrMagnitude > Epsilon) {
            _historyPoints.Add(current);
            if (_historyPoints.Count > maxHistoryPoints) {
                _historyPoints.RemoveAt(0);
            }
        }

        _hasState = true;
        _state = state;
        RebuildFutureTrajectory(state);
    }

    private void OnDisable() {
        _hasState = false;
        _historyPoints.Clear();
        _futurePoints.Clear();
    }

    private void OnDrawGizmos() {
        if (!drawTrajectory || !_hasState) {
            return;
        }

        Gizmos.color = Color.green;
        for (var i = 1; i < _historyPoints.Count; i++) {
            Gizmos.DrawLine(_historyPoints[i - 1], _historyPoints[i]);
        }

        Gizmos.color = Color.blue;
        for (var i = 1; i < _futurePoints.Count; i++) {
            Gizmos.DrawLine(_futurePoints[i - 1], _futurePoints[i]);
        }
    }

    private void RebuildFutureTrajectory(ProjectileState state) {
        _futurePoints.Clear();

        var position = state.Position;
        var height = state.Height;
        var velocity = state.Direction * state.Speed;

        var verticalVelocity = state.VerticalVelocity;
        var gravity = projectileConfig != null ? projectileConfig.gravity : 0f;
        var isBallistic = state.Type == ProjectileType.Ballistic;

        var remainingLifetime = state.Lifetime;
        _futurePoints.Add(position.Flat.ToWorld(height));

        for (var i = 0; i < futureSteps && remainingLifetime > 0f; i++) {
            var step = Mathf.Min(futureStepTime, remainingLifetime);
            position += velocity * step;
            if (isBallistic) {
                verticalVelocity -= gravity * step;
            }

            height += verticalVelocity * step;
            _futurePoints.Add(position.Flat.ToWorld(height));
            remainingLifetime -= step;
        }
    }
}