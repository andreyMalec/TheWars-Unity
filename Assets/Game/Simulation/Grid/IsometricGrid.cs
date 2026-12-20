using System.Collections.Generic;
using UnityEngine;

public readonly struct GridCoord : System.IEquatable<GridCoord> {
    public readonly int Column;
    public readonly int Row;

    public GridCoord(int column, int row) {
        Column = column;
        Row = row;
    }

    public bool Equals(GridCoord other) => Column == other.Column && Row == other.Row;
    public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
    public override int GetHashCode() => System.HashCode.Combine(Column, Row);
    public static bool operator ==(GridCoord a, GridCoord b) => a.Equals(b);
    public static bool operator !=(GridCoord a, GridCoord b) => !a.Equals(b);
    public override string ToString() => $"({Column},{Row})";
}

/**
 * Изометрическая сетка поля боя.
 *
 * Клетка (column, row) проецируется в мировые координаты ромба:
 *   x = (column - row) * cellWidth / 2
 *   y = (column + row) * cellHeight / 2
 * Центр сетки совмещён с началом мировых координат.
 *
 * Половины поля разделены по строкам, чтобы базы стояли по диагонали:
 * Team.Left занимает верхние (лево-верх) ряды, домашний ряд - последний (row = Rows - 1),
 * Team.Right занимает нижние (право-низ) ряды, домашний ряд - первый (row = 0).
 */
public sealed class IsometricGrid {
    private readonly GridConfig _config;
    private readonly Vector2 _centerOffset;

    public int Columns { get; }
    public int Rows { get; }
    public float HalfWidth { get; }
    public float HalfHeight { get; }

    public IsometricGrid(GridConfig config) {
        _config = config;
        Columns = config.Columns;
        Rows = config.Rows;
        HalfWidth = config.CellWidth * 0.5f;
        HalfHeight = config.CellHeight * 0.5f;

        var centerX = (Columns - Rows) * HalfWidth * 0.5f;
        var centerY = (Columns + Rows - 2) * HalfHeight * 0.5f;
        _centerOffset = new Vector2(centerX, centerY);
    }

    public bool IsInside(GridCoord cell) {
        return cell.Column >= 0 && cell.Column < Columns && cell.Row >= 0 && cell.Row < Rows;
    }

    public Vector2 CellCenter(GridCoord cell) {
        return CellCenter(cell.Column, cell.Row);
    }

    public Vector2 CellCenter(int column, int row) {
        var x = (column - row) * HalfWidth - _centerOffset.x;
        var y = (column + row) * HalfHeight - _centerOffset.y;
        return new Vector2(x, y);
    }

    /** Клетка, в которой находится точка (ограничивается пределами сетки). */
    public GridCoord WorldToCell(Vector2 worldPosition) {
        var x = worldPosition.x + _centerOffset.x;
        var y = worldPosition.y + _centerOffset.y;
        var a = x / HalfWidth;
        var b = y / HalfHeight;
        var column = Mathf.FloorToInt((a + b) * 0.5f + 0.5f);
        var row = Mathf.FloorToInt((b - a) * 0.5f + 0.5f);
        return new GridCoord(Mathf.Clamp(column, 0, Columns - 1), Mathf.Clamp(row, 0, Rows - 1));
    }

    /** Клетка под точкой; false, если точка вне поля. */
    public bool TryWorldToCell(Vector2 worldPosition, out GridCoord cell) {
        var x = worldPosition.x + _centerOffset.x;
        var y = worldPosition.y + _centerOffset.y;
        var a = x / HalfWidth;
        var b = y / HalfHeight;
        cell = new GridCoord(
            Mathf.FloorToInt((a + b) * 0.5f + 0.5f),
            Mathf.FloorToInt((b - a) * 0.5f + 0.5f));
        return IsInside(cell);
    }

    public Team TeamForRow(int row) {
        return row >= Rows - LeftHalfRows ? Team.Left : Team.Right;
    }

    public int LeftHalfRows => Mathf.Max(1, Rows / 2);

    public bool IsInTeamHalf(Team team, GridCoord cell) {
        if (!IsInside(cell)) return false;
        return team == Team.Left
            ? cell.Row >= Rows - LeftHalfRows
            : cell.Row < Rows - LeftHalfRows;
    }

    /** Ряд клеток у базы команды (вдоль домашнего края): Left — верхний ряд, Right — нижний. */
    public IEnumerable<GridCoord> GetHomeCells(Team team) {
        var row = team == Team.Left ? Rows - 1 : 0;
        for (var column = 0; column < Columns; column++) {
            yield return new GridCoord(column, row);
        }
    }

    /** Все клетки своей половины поля (для будущего выбора клетки игроком). */
    public IEnumerable<GridCoord> GetTeamHalfCells(Team team) {
        for (var column = 0; column < Columns; column++) {
            for (var row = 0; row < Rows; row++) {
                var cell = new GridCoord(column, row);
                if (IsInTeamHalf(team, cell)) {
                    yield return cell;
                }
            }
        }
    }

    /** Позиция центра базы за домашним краем сетки. */
    public Vector2 GetBasePosition(Team team, float baseRadius) {
        var sum = Vector2.zero;
        var count = 0;
        foreach (var cell in GetHomeCells(team)) {
            sum += CellCenter(cell);
            count++;
        }

        var homeCenter = count > 0 ? sum / count : Vector2.zero;
        // Left — база снаружи верхнего (лево-верхнего) края, Right — нижнего (право-нижнего)
        var outward = team == Team.Left
            ? new Vector2(-HalfWidth, HalfHeight)
            : new Vector2(HalfWidth, -HalfHeight);
        var outwardNormal = outward.normalized;

        // Половина шага до внешнего края домашней клетки плюс радиус базы и отступ
        var edgeMidpoint = homeCenter + outward * 0.5f;
        return edgeMidpoint + outwardNormal * (baseRadius + _config.BaseMargin);
    }

    /** Габариты поля для камеры (по вершинам крайних клеток). */
    public Rect GetWorldBounds() {
        var min = new Vector2(float.MaxValue, float.MaxValue);
        var max = new Vector2(float.MinValue, float.MinValue);

        for (var column = 0; column < Columns; column++) {
            for (var row = 0; row < Rows; row++) {
                var center = CellCenter(column, row);
                min = Vector2.Min(min, center - new Vector2(HalfWidth, HalfHeight));
                max = Vector2.Max(max, center + new Vector2(HalfWidth, HalfHeight));
            }
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
