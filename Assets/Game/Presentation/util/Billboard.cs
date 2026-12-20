using UnityEngine;

/**
 * Поворачивает объект плоскостью к камере (спрайт в 3D-мире).
 * Roll — дополнительный поворот вокруг оси взгляда (для снарядов и турелей).
 * Отражение по X через localScale сохраняется.
 */
[DefaultExecutionOrder(1000)]
public sealed class Billboard : MonoBehaviour {
    public float Roll;

    private Camera _camera;

    public static Billboard Ensure(GameObject target) {
        var billboard = target.GetComponent<Billboard>();
        return billboard != null ? billboard : target.AddComponent<Billboard>();
    }

    private void LateUpdate() {
        Apply();
    }

    public void Apply() {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;
        transform.rotation = _camera.transform.rotation * Quaternion.Euler(0f, 0f, Roll);
    }
}
