using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_INPUT_SYSTEM || ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Ортографическая 3D-камера с заданным углом, смотрящая на точку фокуса на земле:
 *   - pitch — наклон к земле (90 = строго сверху), yaw — поворот вокруг вертикали (45 = классическая изометрия);
 *   - пан: зажатая ПКМ/СКМ + движение мыши (точка земли под курсором остаётся под курсором) или стрелки/WASD;
 *   - зум: колесо мыши (orthographicSize), к точке под курсором.
 * Точка фокуса ограничивается границами поля (если заданы).
 */
public sealed class CameraPanZoom : MonoBehaviour {
    [Header("Angle")]
    [Range(5f, 90f)] [SerializeField] private float pitch = 30f;
    [SerializeField] private float yaw = 45f;
    [Tooltip("Расстояние от камеры до точки фокуса (на картинку ортографической камеры не влияет, только на клиппинг)")]
    [SerializeField] private float distance = 60f;

    [Header("Zoom")]
    [SerializeField] private float zoomSpeedWheel = 2f;
    [SerializeField] private float minOrthographicSize = 4f;
    [SerializeField] private float maxOrthographicSize = 30f;

    [Header("Pan")]
    [SerializeField] private float keyboardPanSpeed = 12f;

    [Header("Bounds на земле: x — мировой X, y — мировой Z (0 = без ограничений)")]
    [SerializeField] private Vector2 boundsCenter;
    [SerializeField] private Vector2 boundsSize;

    private Camera _camera;
    private Vector2 _focus;
    private Vector2 _dragGroundAnchor;
    private bool _dragging;

    public float Pitch {
        get => pitch;
        set {
            pitch = Mathf.Clamp(value, 5f, 90f);
            ApplyTransform();
        }
    }

    public float Yaw {
        get => yaw;
        set {
            yaw = value;
            ApplyTransform();
        }
    }

    private void OnEnable() {
        _camera = GetComponent<Camera>();
        if (_camera == null) return;
        _camera.orthographic = true;
        _camera.nearClipPlane = 0.1f;
        _camera.farClipPlane = Mathf.Max(_camera.farClipPlane, distance * 3f);
        ApplyTransform();
    }

    private void OnValidate() {
        if (_camera != null) ApplyTransform();
    }

    private void LateUpdate() {
        if (_camera == null) return;

        HandleKeyboardPan();
        HandleMouseDragPan();
        HandleWheelZoom();
        ClampToBounds();
        ApplyTransform();
    }

    public void SetBounds(Vector2 center, Vector2 size) {
        boundsCenter = center;
        boundsSize = size;
    }

    public void Configure(float pitchDegrees, float yawDegrees, float orthographicSize) {
        pitch = Mathf.Clamp(pitchDegrees, 5f, 90f);
        yaw = yawDegrees;
        if (_camera == null) _camera = GetComponent<Camera>();
        if (_camera != null) _camera.orthographic = true;
        if (_camera != null && orthographicSize > 0f) {
            _camera.orthographicSize = Mathf.Clamp(orthographicSize, minOrthographicSize, maxOrthographicSize);
        }

        ApplyTransform();
    }

    public void Focus(Vector2 groundPoint) {
        _focus = groundPoint;
        ClampToBounds();
        ApplyTransform();
    }

    private Quaternion Rotation => Quaternion.Euler(pitch, yaw, 0f);

    private void ApplyTransform() {
        var rotation = Rotation;
        transform.rotation = rotation;
        transform.position = _focus.ToWorld() - rotation * Vector3.forward * distance;
    }

    /** Направления "вправо" и "вперёд" экрана, спроецированные на землю. */
    private void GroundAxes(out Vector2 right, out Vector2 forward) {
        var yawRotation = Quaternion.Euler(0f, yaw, 0f);
        right = (yawRotation * Vector3.right).ToGround().normalized;
        forward = (yawRotation * Vector3.forward).ToGround().normalized;
    }

    private void HandleKeyboardPan() {
        float x = 0f, y = 0f;
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard != null) {
            if (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) x -= 1f;
            if (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) x += 1f;
            if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) y += 1f;
            if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) y -= 1f;
        }
#else
        x = Input.GetAxisRaw("Horizontal");
        y = Input.GetAxisRaw("Vertical");
#endif
        if (x == 0f && y == 0f) return;

        GroundAxes(out var right, out var forward);
        _focus += (right * x + forward * y) * (keyboardPanSpeed * Time.deltaTime);
    }

    private void HandleMouseDragPan() {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;

        var draggingNow = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
        if (!draggingNow) {
            _dragging = false;
            return;
        }

        ApplyTransform();
        if (!WorldSpace.TryScreenToGround(_camera, mouse.position.ReadValue(), out var ground)) return;

        if (!_dragging) {
            _dragging = true;
            _dragGroundAnchor = ground;
            return;
        }

        // Сдвигаем фокус так, чтобы точка земли, за которую "схватились", осталась под курсором
        _focus += _dragGroundAnchor - ground;
#endif
    }

    private void HandleWheelZoom() {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;

        var scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.001f) return;

        var screen = mouse.position.ReadValue();
        // Колесо над интерфейсом (окно здания, дебаг-меню) прокручивает его, а не камеру
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        if (AiDebugMenu.IsPointerOver(screen)) return;

        ApplyTransform();
        var hasBefore = WorldSpace.TryScreenToGround(_camera, screen, out var before);

        _camera.orthographicSize = Mathf.Clamp(
            _camera.orthographicSize - scroll * 0.01f * zoomSpeedWheel,
            minOrthographicSize,
            maxOrthographicSize);

        if (!hasBefore) return;
        ApplyTransform();
        if (WorldSpace.TryScreenToGround(_camera, screen, out var after)) {
            _focus += before - after;
        }
#endif
    }

    private void ClampToBounds() {
        if (boundsSize.sqrMagnitude <= 0f) return;

        var half = boundsSize * 0.5f;
        _focus = new Vector2(
            Mathf.Clamp(_focus.x, boundsCenter.x - half.x, boundsCenter.x + half.x),
            Mathf.Clamp(_focus.y, boundsCenter.y - half.y, boundsCenter.y + half.y));
    }
}
