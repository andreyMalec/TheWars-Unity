using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class StatusController : MonoBehaviour {
    [SerializeField] private Transform head;

    private readonly Dictionary<StatusEffectType, Transform> _statusRoots = new();
    private readonly Dictionary<HitNegateReason, Transform> _hitRoots = new();
    private bool _reCheck;

    private void Awake() {
        // Иконка создаётся для каждого статуса, у которого есть префаб в PrefabCollection
        foreach (StatusEffectType type in Enum.GetValues(typeof(StatusEffectType))) {
            InstantiateStatus(type);
        }
    }

    private void InstantiateStatus(StatusEffectType type) {
        var prefabCollection = PrefabCollectionManager.Instance;
        if (prefabCollection == null || prefabCollection.statusEffects == null) return;
        if (!prefabCollection.statusEffects.TryGetValue(type, out var prefab) || prefab == null) return;

        var instance = Instantiate(prefab, head);
        instance.gameObject.SetActive(false);
        _statusRoots[type] = instance.transform;
    }

    public void Present(in UnitState state) {
        if (!state.IsAlive) {
            head.gameObject.SetActive(false);
            return;
        }

        if (!_reCheck) return;
        _reCheck = false;

        foreach (var pair in _statusRoots) {
            pair.Value.gameObject.SetActive(false);
        }

        foreach (var status in state.Statuses.Statuses) {
            if (_statusRoots.TryGetValue(status.Spec.Type, out var root)) {
                root.gameObject.SetActive(true);
            }
        }
    }

    public void OnEvent(UnitEvent e) {
        switch (e) {
            case UnitEvent.HitNegated hitNegated:
                if (PrefabCollectionManager.Instance.hitNegates.TryGetValue(hitNegated.Reason, out var prefab) && prefab != null) {
                    Instantiate(prefab, transform);
                }

                break;

            case UnitEvent.StatusApplied status:
                if (_statusRoots.TryGetValue(status.StatusType, out var root)) {
                    root.gameObject.SetActive(true);
                }

                break;
            case UnitEvent.StatusRemoved status:
                _reCheck = true;
                break;
        }
    }
}