using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class StatusController : MonoBehaviour {
    [SerializeField] private Transform head;

    private Dictionary<StatusEffectType, Transform> _roots = new();
    private bool _reCheck;

    private void Awake() {
        var sleep = Instantiate(PrefabCollectionManager.Instance.sleep, head);
        sleep.gameObject.SetActive(false);
        _roots[StatusEffectType.Sleep] = sleep.transform;

        var stun = Instantiate(PrefabCollectionManager.Instance.stun, head);
        stun.gameObject.SetActive(false);
        _roots[StatusEffectType.Stun] = stun.transform;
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

        _roots[StatusEffectType.Sleep].gameObject.SetActive(sleepActive);
        _roots[StatusEffectType.Stun].gameObject.SetActive(stunActive);
    }

    public void OnEvent(UnitEvent e) {
        switch (e) {
            case UnitEvent.StatusApplied status:
                switch (status.StatusType) {
                    case StatusEffectType.Sleep:
                        _roots[StatusEffectType.Sleep].gameObject.SetActive(true);
                        break;
                    case StatusEffectType.Stun:
                        _roots[StatusEffectType.Stun].gameObject.SetActive(true);
                        break;
                }

                break;
            case UnitEvent.StatusRemoved status:
                _reCheck = true;
                break;
        }
    }
}