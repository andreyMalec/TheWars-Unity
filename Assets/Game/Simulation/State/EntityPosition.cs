using System;
using UnityEngine;

/**
 * Позиция сущности: (x, y) — изометрическая плоскость поля боя, height — высота над ней.
 * Неявно преобразуется в Vector2 (плоскость); для операций с сохранением высоты используйте
 * Offset (сдвиг в плоскости) и WithHeight.
 */
[Serializable]
public struct EntityPosition {
    public float x;
    public float y;
    public float height;

    public static readonly EntityPosition Zero = default;

    public EntityPosition(float x, float y, float height = 0f) {
        this.x = x;
        this.y = y;
        this.height = height;
    }

    public EntityPosition(Vector2 flat, float height = 0f) {
        x = flat.x;
        y = flat.y;
        this.height = height;
    }

    public Vector2 Flat => new Vector2(x, y);

    public float FlatSqrDistanceTo(EntityPosition other) {
        var dx = x - other.x;
        var dy = y - other.y;
        return dx * dx + dy * dy;
    }

    /** Разность позиций в плоскости поля. */
    public static Vector2 operator -(EntityPosition a, EntityPosition b) =>
        new Vector2(a.x - b.x, a.y - b.y);

    public static implicit operator Vector2(EntityPosition p) => new Vector2(p.x, p.y);
    public static implicit operator EntityPosition(Vector2 v) => new EntityPosition(v.x, v.y, 0f);

    /** Сдвиг в плоскости поля с сохранением высоты. */
    public EntityPosition Offset(Vector2 delta) => new EntityPosition(x + delta.x, y + delta.y, height);

    public EntityPosition WithHeight(float h) => new EntityPosition(x, y, h);
    public EntityPosition WithFlat(Vector2 flat) => new EntityPosition(flat.x, flat.y, height);

    public override string ToString() => $"({x}, {y}, h={height})";
}
