using UnityEngine;
using UnityEngine.UI;

public sealed class HealthBarRoot : MonoBehaviour {
    private static HealthBarRoot _instance;
    private RectTransform _root;

    public static RectTransform Root {
        get {
            if (_instance == null) {
                var go = new GameObject("HealthBarCanvas");
                _instance = go.AddComponent<HealthBarRoot>();

                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(800, 600);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                go.AddComponent<GraphicRaycaster>();

                _instance._root = go.GetComponent<RectTransform>();
                DontDestroyOnLoad(go);
            }

            return _instance._root;
        }
    }
}
