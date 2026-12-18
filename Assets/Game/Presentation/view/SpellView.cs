using System;
using NaughtyAttributes;
using UnityEngine;

public sealed class SpellView : MonoBehaviour {
    public int EntityId;
    [Expandable] public SpellConfig spellConfig;

    [SerializeField] private Transform scaleRoot;
    [SerializeField] private SpriteRenderer[] fadeRenderers;
    [SerializeField] private ParticleSystem[] particleSystems;
    [SerializeField] private bool fadeWithScale = true;

    private SpellState _state;
    private Vector3 _baseScale = Vector3.one;

    private void Awake() {
        if (fadeRenderers == null || fadeRenderers.Length == 0) {
            fadeRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        if (particleSystems == null || particleSystems.Length == 0) {
            particleSystems = GetComponentsInChildren<ParticleSystem>(true);
        }
    }

    public void Bind(int entityId, SpellConfig config) {
        EntityId = entityId;
        spellConfig = config;
        name = config.name + "_" + entityId;

        if (scaleRoot == null) {
            scaleRoot = transform;
        }

        _baseScale = scaleRoot.localScale;
        foreach (var ps in particleSystems) {
            if (!ps.main.loop) {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = config.duration;
                ps.Play();
            }
        }
    }

    public void Present(SpellState state) {
        _state = state;
        transform.position = new Vector3(state.Position.x, state.Position.y + state.Position.height, 0f);

        var scale = Mathf.Max(0f, state.Scale);
        var radius = Mathf.Max(0f, state.Radius);
        scaleRoot.localScale = _baseScale * (scale * radius);

        if (!fadeWithScale || fadeRenderers == null) return;

        var alpha = Mathf.Clamp01(scale);
        for (var i = 0; i < fadeRenderers.Length; i++) {
            var renderer = fadeRenderers[i];
            if (renderer == null) continue;

            var color = renderer.color;
            color.a = alpha;
            renderer.color = color;
        }
    }

    public void OnEvent(SpellEvent e) {
        switch (e) {
            case SpellEvent.Exploded exploded:
                if (spellConfig != null && spellConfig.explosionPrefab != null) {
                    var explosion = Instantiate(spellConfig.explosionPrefab,
                        new Vector3(exploded.Position.x, exploded.Position.y + exploded.Position.height, 0f),
                        Quaternion.identity);
                    explosion.transform.localScale = Vector3.one * exploded.Radius;
                }

                break;
        }
    }

    private void OnDrawGizmos() {
        if (spellConfig == null) return;

        Gizmos.color = Color.magenta;
        if (_state == null) {
            Gizmos.DrawWireSphere(transform.position, 1f);
        } else {
            var scale = Mathf.Max(0f, _state?.Scale ?? 1f);
            var radius = Mathf.Max(0f, _state?.Radius ?? 1f);
            Gizmos.DrawWireSphere(transform.position, radius * scale);
        }
    }
}