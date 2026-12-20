using UnityEngine;

/**
 * Отрисовка сетки поля боя на земле (плоскость XZ).
 * Линии сетки — LineRenderer'ы чуть выше земли, плюс линия границы половин команд.
 */
public sealed class BattleGridRenderer : MonoBehaviour {
    [SerializeField] private float lineWidth = 0.08f;
    [SerializeField] private float lineHeight = 0.02f;
    [SerializeField] private Color gridColor = new Color(1f, 1f, 1f, 0.3f);
    [SerializeField] private Color splitColor = new Color(1f, 0.3f, 0.3f, 0.45f);
    [SerializeField] private int sortingOrder = -100;

    private Material _material;

    public void Initialize(IsometricGrid grid) {
        var shader = Shader.Find("Sprites/Default");
        _material = shader != null ? new Material(shader) : null;

        var bounds = grid.GetWorldBounds();
        var size = grid.CellSize;

        // Линии вдоль Z (между столбцами)
        for (var column = 0; column <= grid.Columns; column++) {
            var x = bounds.xMin + column * size;
            CreateLine("GridLine", new Vector2(x, bounds.yMin), new Vector2(x, bounds.yMax), gridColor, sortingOrder);
        }

        // Линии вдоль X (между рядами)
        for (var row = 0; row <= grid.Rows; row++) {
            var y = bounds.yMin + row * size;
            CreateLine("GridLine", new Vector2(bounds.xMin, y), new Vector2(bounds.xMax, y), gridColor, sortingOrder);
        }

        // Граница половин: между рядами splitRow-1 (Right) и splitRow (Left)
        var splitRow = grid.Rows - grid.LeftHalfRows;
        var splitY = bounds.yMin + splitRow * size;
        CreateLine("SplitLine", new Vector2(bounds.xMin, splitY), new Vector2(bounds.xMax, splitY), splitColor,
            sortingOrder + 1, lineHeight * 2f);
    }

    private void CreateLine(string objectName, Vector2 from, Vector2 to, Color color, int order, float height = -1f) {
        var h = height >= 0f ? height : lineHeight;
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.SetPosition(0, from.ToWorld(h));
        line.SetPosition(1, to.ToWorld(h));
        // Линия лежит на земле, а не разворачивается к камере
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        line.startWidth = lineWidth;
        line.endWidth = lineWidth;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.loop = false;
        line.startColor = color;
        line.endColor = color;
        if (_material != null) line.material = _material;
        line.sortingOrder = order;
    }
}
