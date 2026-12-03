using UnityEngine;

public static class AabbUtility {
    private const float Epsilon = 0.000001f;

    public static bool Intersects(Vector2 aMin, Vector2 aMax, Vector2 bMin, Vector2 bMax) {
        return aMin.x <= bMax.x && aMax.x >= bMin.x && aMin.y <= bMax.y && aMax.y >= bMin.y;
    }

    public static bool SegmentIntersects(Vector2 min, Vector2 max, Vector2 from, Vector2 to) {
        var dx = to.x - from.x;
        var dy = to.y - from.y;
        var tMin = 0f;
        var tMax = 1f;

        if (!ClipAxis(from.x, dx, min.x, max.x, ref tMin, ref tMax)) {
            return false;
        }

        if (!ClipAxis(from.y, dy, min.y, max.y, ref tMin, ref tMax)) {
            return false;
        }

        return true;
    }

    private static bool ClipAxis(float origin, float delta, float min, float max, ref float tMin, ref float tMax) {
        if (Mathf.Abs(delta) < Epsilon) {
            return origin >= min && origin <= max;
        }

        var inv = 1f / delta;
        var t1 = (min - origin) * inv;
        var t2 = (max - origin) * inv;

        if (t1 > t2) {
            var temp = t1;
            t1 = t2;
            t2 = temp;
        }

        if (t1 > tMin) {
            tMin = t1;
        }

        if (t2 < tMax) {
            tMax = t2;
        }

        return tMin <= tMax;
    }
}
