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
        var sleep = Instantiate(PrefabCollectionManager.Instance.statusEffects[StatusEffectType.Sleep], head);
        sleep.gameObject.SetActive(false);
        _statusRoots[StatusEffectType.Sleep] = sleep.transform;

        var stun = Instantiate(PrefabCollectionManager.Instance.statusEffects[StatusEffectType.Stun], head);
        stun.gameObject.SetActive(false);
        _statusRoots[StatusEffectType.Stun] = stun.transform;
    }

    public void Present(in UnitState state) {
        if (!state.IsAlive) {
            head.gameObject.SetActive(false);
            return;
        }

        if (!_reCheck) return;
        _reCheck = false;
        var sleepActive = false;
        var stunActive = false;

        foreach (var status in state.Statuses.Statuses) {
            if (status.Spec.Type == StatusEffectType.Sleep) {
                sleepActive = true;
            }

            if (status.Spec.Type == StatusEffectType.Stun) {
                stunActive = true;
            }
        }

        _statusRoots[StatusEffectType.Sleep].gameObject.SetActive(sleepActive);
        _statusRoots[StatusEffectType.Stun].gameObject.SetActive(stunActive);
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