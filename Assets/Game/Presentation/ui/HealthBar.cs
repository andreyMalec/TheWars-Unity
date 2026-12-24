using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class HealthBar : ProgressBar {
    // Насколько полоска ближе к камере, чем её юнит: поверх своего юнита, но за теми, кто стоит ближе
    private const float DepthBias = 0.05f;

    // Материалы без теста глубины: иначе полоску (она ниже юнита на экране) закрывает земля
    private static readonly Dictionary<Material, Material> NoDepthMaterials = new();

    private Canvas _worldCanvas;
    private float _scale = -1f;

    /**
     * Переносит полоску из общего оверлей-канваса в собственный world-space канвас.
     * Такая полоска сортируется вместе со спрайтами по глубине и не рисуется поверх юнитов,
     * стоящих ближе к камере. Размер на экране остаётся прежним при любом зуме.
     */
    public void UseWorldSpace(Renderer sortingSource) {
        if (_worldCanvas != null) return;
        var go = new GameObject(name + " Canvas", typeof(RectTransform));
        _worldCanvas = go.AddComponent<Canvas>();
        _worldCanvas.renderMode = RenderMode.WorldSpace;
        if (sortingSource != null) {
            _worldCanvas.sortingLayerID = sortingSource.sortingLayerID;
            _worldCanvas.sortingOrder = sortingSource.sortingOrder;
        }

        ((RectTransform)go.transform).sizeDelta = ((RectTransform)root).sizeDelta;
        Billboard.Ensure(go);
        transform.SetParent(go.transform, false);
        var rect = (RectTransform)root;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;

        foreach (var graphic in GetComponentsInChildren<Graphic>(true)) {
            graphic.material = NoDepth(graphic.material);
        }
    }

    private static Material NoDepth(Material source) {
        if (source == null) return null;
        if (NoDepthMaterials.TryGetValue(source, out var material)) return material;
        material = new Material(source) { name = source.name + " (No Depth)" };
        material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        NoDepthMaterials[source] = material;
        return material;
    }

    public void SetWorldPosition(Vector3 worldPosition) {
        var cam = Camera.main;
        if (cam == null) return;

        if (_worldCanvas != null) {
            var canvasTransform = _worldCanvas.transform;
            canvasTransform.position = worldPosition - cam.transform.forward * DepthBias;
            // Пиксель оверлей-канваса в мировых единицах: полоска того же размера, что и раньше
            var scale = HealthBarRoot.ScaleFactor * WorldUnitsPerPixel(cam);
            if (!Mathf.Approximately(scale, _scale)) {
                _scale = scale;
                canvasTransform.localScale = new Vector3(scale, scale, scale);
            }

            return;
        }

        var screenPoint = cam.WorldToScreenPoint(worldPosition);
        var canvasRect = (RectTransform)root.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null,
                out var localPoint)) {
            ((RectTransform)root).anchoredPosition = localPoint;
        }
    }

    private static float WorldUnitsPerPixel(Camera cam) {
        if (cam.orthographic) return 2f * cam.orthographicSize / Mathf.Max(1, Screen.height);
        var a = cam.ScreenToWorldPoint(new Vector3(0f, 0f, 10f));
        var b = cam.ScreenToWorldPoint(new Vector3(0f, 1f, 10f));
        return (b - a).magnitude;
    }

    public void SetScreenPosition(Vector2 screenPosition) {
        ((RectTransform)root).anchoredPosition = screenPosition;
    }

    public void Present(in UnitState state) {
        if (!state.IsAlive) {
            root.gameObject.SetActive(false);
            return;
        }

        Present(state.Health, state.MaxHealth);
    }

    public void Present(in BaseState state) {
        Present(state.Health, state.MaxHealth);
    }

    private void OnDestroy() {
        if (_worldCanvas != null) Destroy(_worldCanvas.gameObject);
    }
}
