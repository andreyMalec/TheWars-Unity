using UnityEngine;

public static class CircleUtility {
    /** Пересекает ли отрезок [from, to] круг (center, radius). */
    public static bool SegmentIntersectsCircle(Vector2 from, Vector2 to, Vector2 center, float radius) {
        if (radius <= 0f) return false;
        return SegmentCircleDistanceSqr(from, to, center) < radius * radius;
    }

    public static float SegmentCircleDistanceSqr(Vector2 from, Vector2 to, Vector2 center) {
        var segment = to - from;
        var lengthSqr = segment.sqrMagnitude;
        if (lengthSqr <= 0.000001f) {
            return (center - from).sqrMagnitude;
        }

        var t = Mathf.Clamp01(Vector2.Dot(center - from, segment) / lengthSqr);
        var closest = from + segment * t;
        return (center - closest).sqrMagnitude;
    }

    public static bool CirclesIntersect(Vector2 aCenter, float aRadius, Vector2 bCenter, float bRadius) {
        var radius = aRadius + bRadius;
        return (aCenter - bCenter).sqrMagnitude <= radius * radius;
    }

    /** Точка на окружности в направлении от центра к точке. */
    public static Vector2 ClosestPointOnCircle(Vector2 center, float radius, Vector2 point) {
        var delta = point - center;
        var distance = delta.magnitude;
        if (distance <= 0.0001f) {
            return center + new Vector2(radius, 0f);
        }

        return center + delta / distance * radius;
    }
}
