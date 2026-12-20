using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/** Карточка юнита в руке: иконка + количество. Перетаскивается на клетку поля. */
public sealed class HandCardView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler {
    private Image _icon;
    private TMP_Text _countText;
    private CanvasGroup _canvasGroup;
    private DeploymentDragController _drag;
    private bool _dragging;

    public ConfigId UnitConfigId { get; private set; }

    public void Build(DeploymentDragController drag, Vector2 size) {
        _drag = drag;

        var rect = (RectTransform)transform;
        rect.sizeDelta = size;
        var layout = gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = size.x;
        layout.preferredHeight = size.y;

        var background = gameObject.AddComponent<Image>();
        background.color = new Color(0.12f, 0.12f, 0.16f, 0.9f);
        _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        var iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(transform, false);
        var iconRect = (RectTransform)iconObject.transform;
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = new Vector2(4f, 4f);
        iconRect.offsetMax = new Vector2(-4f, -4f);
        _icon = iconObject.AddComponent<Image>();
        _icon.preserveAspect = true;
        _icon.raycastTarget = false;

        var countObject = new GameObject("Count", typeof(RectTransform));
        countObject.transform.SetParent(transform, false);
        var countRect = (RectTransform)countObject.transform;
        countRect.anchorMin = new Vector2(1f, 0f);
        countRect.anchorMax = new Vector2(1f, 0f);
        countRect.pivot = new Vector2(1f, 0f);
        countRect.anchoredPosition = new Vector2(-3f, 1f);
        countRect.sizeDelta = new Vector2(size.x, 24f);
        var countText = countObject.AddComponent<TextMeshProUGUI>();
        countText.alignment = TextAlignmentOptions.BottomRight;
        countText.fontSize = 20f;
        countText.fontStyle = FontStyles.Bold;
        countText.color = Color.white;
        countText.raycastTarget = false;
        _countText = countText;
    }

    public void SetData(ConfigId unitConfigId, Sprite sprite, int count, bool interactable) {
        UnitConfigId = unitConfigId;
        _icon.sprite = sprite;
        _icon.enabled = sprite != null;
        _countText.text = count.ToString();
        _canvasGroup.alpha = interactable ? 1f : 0.5f;
    }

    public void OnBeginDrag(PointerEventData eventData) {
        if (_drag == null || !_drag.BeginCardDrag(UnitConfigId, eventData.position)) {
            eventData.pointerDrag = null;
            return;
        }

        _dragging = true;
        _canvasGroup.alpha = 0.5f;
    }

    public void OnDrag(PointerEventData eventData) {
        if (!_dragging) return;
        _drag.UpdateDrag(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData) {
        if (!_dragging) return;
        _dragging = false;
        _canvasGroup.alpha = 1f;
        _drag.EndDrag(eventData.position);
    }

    private void OnDisable() {
        if (!_dragging) return;
        _dragging = false;
        _drag?.CancelDrag();
    }
}
