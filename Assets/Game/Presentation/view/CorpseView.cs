using UnityEngine;

/**
 * Отображение кучи трупов. Масштаб задаётся радиусом текущего размера кучи,
 * а у горы показывается полоска здоровья — её нужно сломать, чтобы пройти.
 */
public sealed class CorpseView : MonoBehaviour {
    public int EntityId;
    public CorpsePileTier Tier { get; private set; }

    private CorpseConfig _config;
    private HealthBar _healthBar;
    private const float HealthBarYOffset = 2.5f;

    private void Awake() {
        _healthBar = Instantiate(PrefabCollectionManager.Instance.hpProgress, HealthBarRoot.Root)
            .GetComponent<HealthBar>();
        _healthBar.gameObject.SetActive(false);
    }

    public void Bind(int entityId, CorpseConfig config, CorpsePileTier tier) {
        EntityId = entityId;
        _config = config;
        Tier = tier;
        name = config.name + "_" + tier + "_" + entityId;
        transform.localScale = new Vector3(Random.Range(0f, 1f) > 0.5f ? 1f : -1f, 1, 1);
    }

    public void Present(CorpseState state) {
        transform.position = new Vector3(state.Position.x, state.Position.y, 0f);

        if (state.IsMountain) {
            _healthBar.gameObject.SetActive(true);
            _healthBar.Present(state.Health, state.MaxHealth);
            _healthBar.SetWorldPosition(state.Position + Vector2.up * HealthBarYOffset);
        } else {
            _healthBar.gameObject.SetActive(false);
        }
    }

    private void OnDestroy() {
        if (_healthBar != null) {
            Destroy(_healthBar.gameObject);
        }
    }
}

