using System;
using UnityEngine;

public class RotationOverTime : MonoBehaviour {
    [SerializeField] private float rotationSpeed = 360f;
    [SerializeField] private bool isRotating = false;

    private void Awake() {
        isRotating = true;
    }

    private void Update() {
        if (!isRotating) return;
        transform.Rotate(Vector3.forward, rotationSpeed * Time.deltaTime);
    }
}