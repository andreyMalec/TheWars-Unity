using System;
using UnityEngine;

public class HitEffect : MonoBehaviour {
    [SerializeField] private Animator animator;
    [SerializeField] private ParticleSystem particleSystem;
    private float _timer;

    private void Awake() {
        if (animator != null) {
            _timer = animator.runtimeAnimatorController.animationClips[0].length;
        } else if (particleSystem != null) {
            _timer = Math.Max(particleSystem.main.duration, particleSystem.main.startLifetime.constantMax);
        }
    }

    private void OnValidate() {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (particleSystem == null)
            particleSystem = GetComponent<ParticleSystem>();
    }

    private void FixedUpdate() {
        if (_timer > 0f) {
            _timer -= Time.fixedDeltaTime;
            if (_timer <= 0f) {
                Destroy(gameObject);
            }
        }
    }
}