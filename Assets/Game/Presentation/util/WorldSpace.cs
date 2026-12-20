using UnityEngine;

/**
 * Перевод координат симуляции в 3D-мир:
 *   симуляция (x, y) — плоскость земли  ->  мир (X, Z);
 *   высота симуляции                    ->  мир Y.
 */
public static class WorldSpace {
    public const float GroundY = 0f;

    public static Vector3 ToWorld(this EntityPosition p) {
        return new Vector3(p.x, GroundY + p.height, p.y);
    }

    public static Vector3 ToWorld(this Vector2 ground, float height = 0f) {
        return new Vector3(ground.x, GroundY + height, ground.y);
    }

    public static Vector2 ToGround(this Vector3 world) {
        return new Vector2(world.x, world.z);
    }

    /** Точка земли под экранной точкой (пересечение луча камеры с плоскостью земли). */
    public static bool TryScreenToGround(Camera camera, Vector2 screenPosition, out Vector2 ground) {
        ground = Vector2.zero;
        if (camera == null) return false;

        var ray = camera.ScreenPointToRay(screenPosition);
        var plane = new Plane(Vector3.up, new Vector3(0f, GroundY, 0f));
        if (!plane.Raycast(ray, out var distance)) return false;

        ground = ray.GetPoint(distance).ToGround();
        return true;
    }

    /** Угол (в градусах) направления from -> to на экране; для поворота билбордов вокруг оси взгляда. */
    public static float ScreenAngle(Camera camera, Vector3 from, Vector3 to) {
        if (camera == null) return 0f;
        var a = camera.WorldToScreenPoint(from);
        var b = camera.WorldToScreenPoint(to);
        var d = b - a;
        if (d.sqrMagnitude < 0.000001f) return 0f;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    /** Знак направления по горизонтали экрана: 1 — вправо, -1 — влево, 0 — не определено. */
    public static float ScreenSideSign(Camera camera, Vector3 from, Vector3 to) {
        if (camera == null) return 0f;
        var dx = camera.WorldToScreenPoint(to).x - camera.WorldToScreenPoint(from).x;
        if (Mathf.Abs(dx) < 0.0001f) return 0f;
        return Mathf.Sign(dx);
    }
}
