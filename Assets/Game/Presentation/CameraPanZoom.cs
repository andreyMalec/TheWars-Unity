using UnityEngine;
#if UNITY_INPUT_SYSTEM || ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/**
 * Панорама и зум камеры на новой Input System:
 *   - Пан: зажатая ПКМ/СКМ + движение мыши, или стрелки/WASD.
 *   - Зум: колесо мыши (изменяет orthographicSize ортографической камеры).
 * Камера ограничивается границами поля боя (если заданы).
 */
public sealed class CameraPanZoom : MonoBehaviour {
    [Header("Zoom")]
    [SerializeField] private float zoomSpeedWheel = 2f;
    [SerializeField] private float minOrthographicSize = 4f;
    [SerializeField] private float maxOrthographicSize = 30f;

    [Header("Pan")]
    [SerializeField] private float keyboardPanSpeed = 12f;

    [Header("Bounds (0 = без ограничений)")]
    [SerializeField] private Vector2 boundsCenter;
    [SerializeField] private Vector2 boundsSize;

    private Camera _camera;
    private Vector3 _lastMouseWorldPosition;
    private bool _dragging;

    private void OnEnable() {
        _camera = GetComponent<Camera>();
    }

    private void Update() {
        if (_camera == null) return;

        HandleKeyboardPan();
        HandleMouseDragPan();
        HandleWheelZoom();
        ClampToBounds();
    }

    public void SetBounds(Vector2 center, Vector2 size) {
        boundsCenter = center;
        boundsSize = size;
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
        if (x != 0f || y != 0f) {
            transform.position += new Vector3(x, y, 0f) * (keyboardPanSpeed * Time.deltaTime);
        }
    }

    private void HandleMouseDragPan() {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;

        var draggingNow = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
        var mouseWorld = _camera.ScreenToWorldPoint(mouse.position.ReadValue());

        if (draggingNow && !_dragging) {
            _dragging = true;
            _lastMouseWorldPosition = mouseWorld;
        } else if (!draggingNow && _dragging) {
            _dragging = false;
        } else if (_dragging) {
            var delta = _lastMouseWorldPosition - mouseWorld;
            delta.z = 0f;
            transform.position += delta;
        }
#endif
    }

    private void HandleWheelZoom() {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;

        var scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.001f) return;

        // Зум к точке под курсором: приближаем камеру так, чтобы точка под мышью осталась на месте
        var mouseWorldBefore = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
        var targetSize = Mathf.Clamp(
            _camera.orthographicSize - scroll * 0.01f * zoomSpeedWheel,
            minOrthographicSize,
            maxOrthographicSize);
        _camera.orthographicSize = targetSize;

        var mouseWorldAfter = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
        var delta = mouseWorldBefore - mouseWorldAfter;
        delta.z = 0f;
        transform.position += delta;
#endif
    }

    private void ClampToBounds() {
        if (boundsSize.sqrMagnitude <= 0f) return;

        var halfHeight = _camera.orthographicSize;
        var halfWidth = halfHeight * _camera.aspect;
        var halfBounds = boundsSize * 0.5f;

        var position = transform.position;
        var minX = boundsCenter.x - halfBounds.x + halfWidth;
        var maxX = boundsCenter.x + halfBounds.x - halfWidth;
        var minY = boundsCenter.y - halfBounds.y + halfHeight;
        var maxY = boundsCenter.y + halfBounds.y - halfHeight;
        var clampedX = minX <= maxX ? Mathf.Clamp(position.x, minX, maxX) : boundsCenter.x;
        var clampedY = minY <= maxY ? Mathf.Clamp(position.y, minY, maxY) : boundsCenter.y;
        transform.position = new Vector3(clampedX, clampedY, position.z);
    }
}
