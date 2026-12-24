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
        _healthBar.UseWorldSpace(GetComponentInChildren<Renderer>());
        _healthBar.gameObject.SetActive(false);
        Billboard.Ensure(gameObject);
    }

    public void Bind(int entityId, CorpseConfig config, CorpsePileTier tier) {
        EntityId = entityId;
        _config = config;
        Tier = tier;
        name = config.name + "_" + tier + "_" + entityId;
        transform.localScale = new Vector3(Random.Range(0f, 1f) > 0.5f ? 1f : -1f, 1, 1);
    }

    public void Present(CorpseState state) {
        transform.position = state.Position.ToWorld();

        if (state.IsMountain) {
            _healthBar.gameObject.SetActive(true);
            _healthBar.Present(state.Health, state.MaxHealth);
            var cam = Camera.main;
            var up = cam != null ? cam.transform.up : Vector3.up;
            _healthBar.SetWorldPosition(transform.position + up * HealthBarYOffset);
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

