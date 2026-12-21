using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/**
 * Рука игрока внизу экрана: по одной карточке на тип юнита с количеством.
 * Пока юнита перетаскивают с поля, внизу показывается зона "Вернуть в руку".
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
    private RectTransform _returnZone;
    private Image _returnZoneImage;
    private static readonly Color ReturnZoneColor = new Color(0.25f, 0.45f, 0.75f, 0.35f);
    private static readonly Color ReturnZoneHoverColor = new Color(0.35f, 0.75f, 0.45f, 0.6f);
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

    /** Экранная точка над зоной возврата юнита в руку. */
    public bool IsOverReturnZone(Vector2 screenPosition) {
        return _returnZone != null &&
               RectTransformUtility.RectangleContainsScreenPoint(_returnZone, screenPosition, null);
    }

    private void LateUpdate() {
        if (_returnZone == null || _drag == null) return;
        var show = _drag.IsFieldDragging;
        if (_returnZone.gameObject.activeSelf != show) _returnZone.gameObject.SetActive(show);
        if (!show) return;
        _returnZoneImage.color = IsOverReturnZone(_drag.PointerPosition) ? ReturnZoneHoverColor : ReturnZoneColor;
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

        // Зона возврата юнита с поля в руку (под карточками)
        var zoneObject = new GameObject("ReturnZone", typeof(RectTransform));
        zoneObject.transform.SetParent(canvasObject.transform, false);
        _returnZone = (RectTransform)zoneObject.transform;
        _returnZone.anchorMin = new Vector2(0.2f, 0f);
        _returnZone.anchorMax = new Vector2(0.8f, 0f);
        _returnZone.pivot = new Vector2(0.5f, 0f);
        _returnZone.anchoredPosition = Vector2.zero;
        _returnZone.sizeDelta = new Vector2(0f, cardSize.y + bottomOffset * 2f);
        _returnZoneImage = zoneObject.AddComponent<Image>();
        _returnZoneImage.color = ReturnZoneColor;
        _returnZoneImage.raycastTarget = false;
        var zoneLabelObject = new GameObject("Label", typeof(RectTransform));
        zoneLabelObject.transform.SetParent(_returnZone, false);
        var zoneLabelRect = (RectTransform)zoneLabelObject.transform;
        zoneLabelRect.anchorMin = Vector2.zero;
        zoneLabelRect.anchorMax = Vector2.one;
        zoneLabelRect.offsetMin = Vector2.zero;
        zoneLabelRect.offsetMax = Vector2.zero;
        var zoneLabel = zoneLabelObject.AddComponent<TextMeshProUGUI>();
        zoneLabel.text = "Вернуть в руку";
        zoneLabel.fontSize = 18f;
        zoneLabel.fontStyle = FontStyles.Bold;
        zoneLabel.alignment = TextAlignmentOptions.Center;
        zoneLabel.raycastTarget = false;
        zoneObject.SetActive(false);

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
