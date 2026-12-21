using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum Orientation {
    Vertical,
    Horizontal
}

public class ProgressBar : MonoBehaviour {
    [SerializeField] protected Orientation orientation;
    [SerializeField] protected Transform root;
    [SerializeField] protected SpriteRenderer sprite;
    [SerializeField] protected Image image;
    [SerializeField] protected TMP_Text valueText;

    [Header("Debug")]
    [SerializeField] protected int value;

    [SerializeField] protected int maxValue;

    private Vector2 _size;
    private bool _needValue;
    private bool _sprite;
    private bool _filled;

    private void Awake() {
        _needValue = valueText != null;
        _sprite = sprite != null;
        _filled = !_sprite && image != null && image.type == Image.Type.Filled;
        if (_sprite)
            _size = sprite.size;
        else if (!_filled)
            _size = image.rectTransform.sizeDelta;
    }

    private bool _presented;

    public void Present(int v, int maxV) {
        // Без изменений ничего не трогаем: иначе текст и канвас пересобираются каждый кадр
        if (_presented && v == value && maxV == maxValue) return;
        _presented = true;
        value = v;
        maxValue = maxV;
        var healthRatio = Mathf.Clamp01((float)value / maxValue);
        if (_filled) {
            image.fillAmount = healthRatio;
        } else if (orientation == Orientation.Horizontal) {
            if (_sprite)
                sprite.size = new Vector2(_size.x * healthRatio, _size.y);
            else
                image.rectTransform.sizeDelta = new Vector2(_size.x * healthRatio, _size.y);
        } else {
            if (_sprite)
                sprite.size = new Vector2(_size.x, _size.y * healthRatio);
            else
                image.rectTransform.sizeDelta = new Vector2(_size.x, _size.y * healthRatio);
        }

        if (_needValue)
            valueText.text = value.ToString();
    }
}
