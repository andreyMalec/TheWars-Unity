using UnityEngine;
using UnityEngine.UI;

public sealed class HealthBarRoot : MonoBehaviour {
    private static HealthBarRoot _instance;
    private RectTransform _root;
    private Canvas _canvas;

    /** Масштаб оверлей-канваса (пикселей экрана на единицу канваса). */
    public static float ScaleFactor {
        get {
            var root = Root;
            return _instance._canvas != null ? _instance._canvas.scaleFactor : 1f;
        }
    }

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
                _instance._canvas = canvas;
                DontDestroyOnLoad(go);
            }

            return _instance._root;
        }
    }
}
