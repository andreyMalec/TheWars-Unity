using UnityEngine;

public class HealthBar : ProgressBar {
    public void SetWorldPosition(Vector2 worldPosition) {
        var cam = Camera.main;
        if (cam == null) return;
        var screenPoint = cam.WorldToScreenPoint(worldPosition);
        var canvasRect = (RectTransform)root.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null,
                out var localPoint)) {
            ((RectTransform)root).anchoredPosition = localPoint;
        }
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
}