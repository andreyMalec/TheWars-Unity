using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/** Сборка простого UI кодом (как рука игрока): панели, тексты, кнопки, ползунок, чекбокс. */
public static class UiKit {
    public static readonly Color PanelColor = new Color(0.1f, 0.1f, 0.13f, 0.94f);
    public static readonly Color SectionColor = new Color(1f, 1f, 1f, 0.05f);
    public static readonly Color ButtonColor = new Color(0.26f, 0.42f, 0.62f, 1f);
    public static readonly Color AccentButtonColor = new Color(0.25f, 0.55f, 0.3f, 1f);
    public static readonly Color DangerButtonColor = new Color(0.6f, 0.25f, 0.22f, 1f);
    public static readonly Color MutedText = new Color(0.75f, 0.75f, 0.8f, 1f);
    public static readonly Color GoodText = new Color(0.55f, 0.95f, 0.55f, 1f);
    public static readonly Color WarnText = new Color(1f, 0.75f, 0.35f, 1f);

    public static RectTransform Rect(string name, Transform parent) {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Stretch(RectTransform rect, float padding = 0f) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    public static VerticalLayoutGroup Column(Transform parent, float spacing = 4f, int padding = 0, Color? background = null) {
        var rect = Rect("Column", parent);
        if (background.HasValue) {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = background.Value;
        }

        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    public static HorizontalLayoutGroup Row(Transform parent, float spacing = 4f) {
        var rect = Rect("Row", parent);
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return layout;
    }

    public static TextMeshProUGUI Text(Transform parent, string text, float size = 13f,
        FontStyles style = FontStyles.Normal, Color? color = null, bool flexible = true) {
        var rect = Rect("Text", parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color ?? Color.white;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
        // Иконки ресурсов: <sprite name="Food">
        label.spriteAsset = ResourceIcons.SpriteAsset;
        if (flexible) {
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
        }

        return label;
    }

    public static Button Button(Transform parent, string text, UnityAction onClick, Color? color = null,
        float width = -1f, float height = 26f) {
        var rect = Rect("Button", parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color ?? ButtonColor;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.5f);
        button.colors = colors;
        if (onClick != null) button.onClick.AddListener(onClick);

        var element = rect.gameObject.AddComponent<LayoutElement>();
        element.minHeight = height;
        element.preferredHeight = height;
        if (width > 0f) {
            element.preferredWidth = width;
            element.minWidth = width;
        } else {
            element.flexibleWidth = 1f;
        }

        var label = Text(rect, text, 12f, FontStyles.Bold, Color.white, false);
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(label.rectTransform, 2f);
        return button;
    }

    public static void SetLabel(Button button, string text) {
        var label = button.GetComponentInChildren<TMP_Text>();
        if (label != null && label.text != text) label.text = text;
    }

    public static Image Icon(Transform parent, Sprite sprite, float size) {
        var rect = Rect("Icon", parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.enabled = sprite != null;
        image.raycastTarget = false;
        var element = rect.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = size;
        element.preferredHeight = size;
        element.minWidth = size;
        element.minHeight = size;
        return image;
    }

    public static Slider Slider(Transform parent, float height = 18f) {
        var root = Rect("Slider", parent);
        var element = root.gameObject.AddComponent<LayoutElement>();
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleWidth = 1f;

        var background = Rect("Background", root);
        Stretch(background);
        background.anchorMin = new Vector2(0f, 0.35f);
        background.anchorMax = new Vector2(1f, 0.65f);
        background.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);

        var fillArea = Rect("Fill Area", root);
        fillArea.anchorMin = new Vector2(0f, 0.35f);
        fillArea.anchorMax = new Vector2(1f, 0.65f);
        fillArea.offsetMin = new Vector2(5f, 0f);
        fillArea.offsetMax = new Vector2(-5f, 0f);
        var fill = Rect("Fill", fillArea);
        fill.sizeDelta = new Vector2(10f, 0f);
        fill.gameObject.AddComponent<Image>().color = new Color(0.4f, 0.65f, 0.95f, 1f);

        var handleArea = Rect("Handle Slide Area", root);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(8f, 0f);
        handleArea.offsetMax = new Vector2(-8f, 0f);
        var handle = Rect("Handle", handleArea);
        handle.sizeDelta = new Vector2(16f, 0f);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.wholeNumbers = true;
        return slider;
    }

    public static Toggle Toggle(Transform parent, string text, bool isOn, UnityAction<bool> onChanged) {
        var row = Row(parent, 6f);
        var box = Rect("Box", row.transform);
        var boxElement = box.gameObject.AddComponent<LayoutElement>();
        boxElement.preferredWidth = 18f;
        boxElement.preferredHeight = 18f;
        boxElement.minWidth = 18f;
        boxElement.minHeight = 18f;
        var boxImage = box.gameObject.AddComponent<Image>();
        boxImage.color = new Color(1f, 1f, 1f, 0.2f);

        var check = Rect("Check", box);
        Stretch(check, 3f);
        var checkImage = check.gameObject.AddComponent<Image>();
        checkImage.color = GoodText;
        checkImage.raycastTarget = false;

        Text(row.transform, text, 12f);

        var toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = boxImage;
        toggle.graphic = checkImage;
        toggle.isOn = isOn;
        if (onChanged != null) toggle.onValueChanged.AddListener(onChanged);
        // Клик по подписи тоже переключает
        var hit = row.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        return toggle;
    }

    public static Canvas OverlayCanvas(string name, Transform parent, int sortingOrder, Vector2 referenceResolution) {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    public static Sprite SpriteOf(GameObject prefab) {
        if (prefab == null) return null;
        var renderer = prefab.GetComponentInChildren<SpriteRenderer>();
        return renderer != null ? renderer.sprite : null;
    }

    public static void Clear(Transform root) {
        for (var i = root.childCount - 1; i >= 0; i--) {
            var child = root.GetChild(i).gameObject;
            child.SetActive(false);
            UnityEngine.Object.Destroy(child);
        }
    }
}
