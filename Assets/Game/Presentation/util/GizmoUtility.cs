using UnityEngine;

/**
 * Гизмо для 3D-мира с билбордами:
 *   - данные в пространстве спрайта (коллайдеры, слоты, точки вылета) рисуются через transform объекта —
 *     в плоскости спрайта, с учётом поворота к камере и отражения по X;
 *   - данные симуляции на земле (дальности атак, радиусы, прямоугольник базы) рисуются плоско на земле (XZ).
 */
public static class GizmoUtility {
    private const int CircleSegments = 48;

    /** Точка из локального пространства спрайта объекта в мир. */
    public static Vector3 SpritePoint(Transform transform, Vector2 local) {
        return transform.TransformPoint(new Vector3(local.x, local.y, 0f));
    }

    public static Vector3 SpritePoint(Transform transform, Vector3 local) {
        return transform.TransformPoint(local);
    }

    /** Точка на земле под объектом (симуляция: x — мировой X, y — мировой Z). */
    public static Vector3 GroundUnder(Transform transform) {
        var p = transform.position;
        return new Vector3(p.x, WorldSpace.GroundY, p.z);
    }

    /** Окружность в горизонтальной плоскости (на земле или на высоте центра). */
    public static void FlatCircle(Vector3 center, float radius) {
        if (radius <= 0f) return;

        var prev = center + new Vector3(radius, 0f, 0f);
        for (var i = 1; i <= CircleSegments; i++) {
            var angle = i * Mathf.PI * 2f / CircleSegments;
            var next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }

    /** Прямоугольник на земле: min/max в координатах симуляции (x — X, y — Z). */
    public static void GroundRect(Vector2 min, Vector2 max, float y = WorldSpace.GroundY) {
        var a = new Vector3(min.x, y, min.y);
        var b = new Vector3(min.x, y, max.y);
        var c = new Vector3(max.x, y, max.y);
        var d = new Vector3(max.x, y, min.y);
        Gizmos.DrawLine(a, b);
        Gizmos.DrawLine(b, c);
        Gizmos.DrawLine(c, d);
        Gizmos.DrawLine(d, a);
    }

    /** Замкнутый многоугольник в пространстве спрайта. */
    public static void SpritePolygon(Transform transform, Vector2[] points) {
        if (points == null || points.Length < 2) return;

        for (var i = 0; i < points.Length; i++) {
            var a = SpritePoint(transform, points[i]);
            var b = SpritePoint(transform, points[(i + 1) % points.Length]);
            Gizmos.DrawLine(a, b);
        }
    }

    /** Прямоугольник в пространстве спрайта. */
    public static void SpriteRect(Transform transform, Vector2 min, Vector2 max) {
        SpritePolygon(transform, new[] {
            new Vector2(min.x, min.y),
            new Vector2(min.x, max.y),
            new Vector2(max.x, max.y),
            new Vector2(max.x, min.y),
        });
    }
}