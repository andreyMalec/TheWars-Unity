using System;
using UnityEngine;

public class Satellite : MonoBehaviour {
    [SerializeField] private GameObject satellitePrefab;
    private GameObject _instance;

    private void Awake() {
        _instance = Instantiate(satellitePrefab);
    }

    private void Update() {
        _instance.transform.position = transform.position;
        _instance.transform.rotation = transform.rotation;
    }

    private void OnDestroy() {
        if (_instance != null) {
            foreach (var ps in _instance.GetComponentsInChildren<ParticleSystem>()) {
                ps.Stop();
            }
        }
    }
}