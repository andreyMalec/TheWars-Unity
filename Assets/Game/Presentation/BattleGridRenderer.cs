using System.Collections.Generic;
using UnityEngine;

/**
 * Отрисовка изометрической сетки поля боя.
 * Каждое ребро клетки — отдельный LineRenderer с двумя точками,
 * плюс линия границы половин команд (по строкам).
 */
public sealed class BattleGridRenderer : MonoBehaviour {
    [SerializeField] private float lineWidth = 0.08f;
    [SerializeField] private Color gridColor = new Color(1f, 1f, 1f, 0.3f);
    [SerializeField] private Color splitColor = new Color(1f, 0.3f, 0.3f, 0.45f);
    [SerializeField] private int sortingOrder = -100;

    private Material _material;

    public void Initialize(IsometricGrid grid) {
        var shader = Shader.Find("Sprites/Default");
        _material = shader != null ? new Material(shader) : null;

        var hw = grid.HalfWidth;
        var hh = grid.HalfHeight;

        for (var column = 0; column < grid.Columns; column++) {
            for (var row = 0; row < grid.Rows; row++) {
                var center = grid.CellCenter(column, row);
                var top = center + new Vector2(0f, hh);
                var right = center + new Vector2(hw, 0f);
                var bottom = center - new Vector2(0f, hh);
                var left = center - new Vector2(hw, 0f);

                // Уникальные рёбра ромба (общие с соседом справа и сверху)
                CreateLine("CellEdge", top, right, gridColor, sortingOrder);
                CreateLine("CellEdge", top, left, gridColor, sortingOrder);

                // Внешние рёбра по западной и нижней границам поля
                if (column == 0) {
                    CreateLine("CellEdge", left, bottom, gridColor, sortingOrder);
                }

                if (row == 0) {
                    CreateLine("CellEdge", right, bottom, gridColor, sortingOrder);
                }
            }
        }

        // Граница половин: между рядами splitRow-1 (Right) и splitRow (Left),
        // проходит по серединам общих рёбер клеток этих рядов
        var splitRow = grid.Rows - grid.LeftHalfRows;
        var firstMid = MidBetweenRows(grid, 0, splitRow);
        var lastMid = MidBetweenRows(grid, grid.Columns - 1, splitRow);
        CreateLine("SplitLine", firstMid, lastMid, splitColor, sortingOrder + 1);
    }

    private static Vector2 MidBetweenRows(IsometricGrid grid, int column, int splitRow) {
        var upper = grid.CellCenter(column, Mathf.Clamp(splitRow - 1, 0, grid.Rows - 1));
        var lower = grid.CellCenter(column, Mathf.Clamp(splitRow, 0, grid.Rows - 1));
        return (upper + lower) * 0.5f;
    }

    private void CreateLine(string objectName, Vector2 from, Vector2 to, Color color, int order) {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);

        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.SetPosition(0, new Vector3(from.x, from.y, 0f));
        line.SetPosition(1, new Vector3(to.x, to.y, 0f));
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
