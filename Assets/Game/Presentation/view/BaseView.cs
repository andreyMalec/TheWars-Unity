using System;
using UnityEngine;

public sealed class BaseView : MonoBehaviour {
    public int EntityId;
    public Transform[] slots;
    [SerializeField] private Vector2 healthBarOffset = new Vector2(30, 30);

    private HealthBar _healthBar;
    private bool _healthBarPositioned;

    private void Awake() {
        _healthBar = Instantiate(PrefabCollectionManager.Instance.baseHpProgress, HealthBarRoot.Root)
            .GetComponent<HealthBar>();
    }

    public void Bind(int entityId, BaseConfig baseConfig) {
        EntityId = entityId;
        name = baseConfig.name + "_" + entityId;
    }

    public void Present(BaseState state) {
        var scaleX = state.Team == Team.Left ? 1f : -1f;
        transform.localScale = new Vector3(scaleX, 1f, 1f);
        transform.position = new Vector3(state.Position.x, state.Position.y, 0f);

        for (int i = 0; i < state.Slots.Length; i++) {
            slots[i].gameObject.SetActive(state.Slots[i].IsActive);
        }

        _healthBar.Present(state);

        if (!_healthBarPositioned) {
            var t = (RectTransform)_healthBar.transform;
            if (state.Team == Team.Left) {
                t.SetPivotAndAnchors(new Vector2(0f, 1f));
            } else {
                t.SetPivotAndAnchors(new Vector2(1f, 1f));
            }
            _healthBar.SetScreenPosition(new Vector2(scaleX * healthBarOffset.x, -healthBarOffset.y));

            _healthBarPositioned = true;
        }
    }

    private void OnDestroy() {
        if (_healthBar != null)
            Destroy(_healthBar.gameObject);
    }
}