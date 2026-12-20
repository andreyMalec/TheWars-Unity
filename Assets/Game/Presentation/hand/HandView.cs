using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/**
 * Рука игрока внизу экрана: по одной карточке на тип юнита с количеством.
 * UI строится кодом (отдельный overlay-канвас), префабы не нужны.
 */
public sealed class HandView : MonoBehaviour {
    [SerializeField] private Vector2 cardSize = new Vector2(64f, 80f);
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float bottomOffset = 8f;
    [SerializeField] private int canvasSortingOrder = 10;
    [SerializeField] private Vector2 referenceResolution = new Vector2(800f, 600f);

    private readonly List<HandCardView> _cards = new();
    private ConfigDatabase _db;
    private DeploymentDragController _drag;
    private RectTransform _root;
    private int _presentedVersion = -1;
    private bool _presentedInteractable;

    public void Initialize(ConfigDatabase db, DeploymentDragController drag) {
        _db = db;
        _drag = drag;
        BuildCanvas();
    }

    public void Present(BaseState state, bool interactable) {
        if (_root == null || state == null) return;

        var hand = state.Hand;
        if (hand.Version == _presentedVersion && interactable == _presentedInteractable) return;
        // Не перестраиваем руку посреди перетаскивания карточки — догоним после отпускания
        if (_drag != null && _drag.IsCardDragging) return;

        _presentedVersion = hand.Version;
        _presentedInteractable = interactable;

        var entries = hand.Entries;
        for (var i = 0; i < entries.Count; i++) {
            var card = i < _cards.Count ? _cards[i] : CreateCard();
            card.gameObject.SetActive(true);
            var config = _db.GetConfig<UnitConfig>(entries[i].UnitConfigId);
            card.SetData(entries[i].UnitConfigId, GetSprite(config), entries[i].Count, interactable);
        }

        for (var i = entries.Count; i < _cards.Count; i++) {
            _cards[i].gameObject.SetActive(false);
        }
    }

    private HandCardView CreateCard() {
        var go = new GameObject("HandCard", typeof(RectTransform));
        go.transform.SetParent(_root, false);
        var card = go.AddComponent<HandCardView>();
        card.Build(_drag, cardSize);
        _cards.Add(card);
        return card;
    }

    private static Sprite GetSprite(UnitConfig config) {
        if (config == null || config.prefab == null) return null;
        var renderer = config.prefab.GetComponentInChildren<SpriteRenderer>();
        return renderer != null ? renderer.sprite : null;
    }

    private void BuildCanvas() {
        var canvasObject = new GameObject("HandCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        canvasObject.AddComponent<GraphicRaycaster>();

        var rootObject = new GameObject("Hand", typeof(RectTransform));
        rootObject.transform.SetParent(canvasObject.transform, false);
        _root = (RectTransform)rootObject.transform;
        _root.anchorMin = new Vector2(0.5f, 0f);
        _root.anchorMax = new Vector2(0.5f, 0f);
        _root.pivot = new Vector2(0.5f, 0f);
        _root.anchoredPosition = new Vector2(0f, bottomOffset);

        var layout = rootObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var fitter = rootObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }
}
