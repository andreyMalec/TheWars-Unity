using UnityEngine;

public static class BaseBoundsUtility {
    public static bool ContainsPoint(BaseState baseState, BaseConfig baseConfig, Vector2 point) {
        GetWorldBounds(baseState, baseConfig, out var min, out var max);
        return point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y;
    }

    public static bool SegmentIntersects(BaseState baseState, BaseConfig baseConfig, Vector2 from, Vector2 to) {
        GetWorldBounds(baseState, baseConfig, out var min, out var max);
        return AabbUtility.SegmentIntersects(min, max, from, to);
    }

    public static void GetWorldBounds(BaseState baseState, BaseConfig baseConfig, out Vector2 min, out Vector2 max) {
        var origin = baseState.Position;
        var offset = baseConfig.colliderOffset;
        var size = baseConfig.colliderSize;

        min = origin + offset - size * 0.5f;
        max = origin + offset + size * 0.5f;
    }
}