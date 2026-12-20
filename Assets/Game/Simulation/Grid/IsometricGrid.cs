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
 * Сетка поля боя на земле (плоскость симуляции: x — мировой X, y — мировой Z, высота — мировой Y).
 *
 * Клетки квадратные: клетка (column, row) имеет центр
 *   x = (column - (Columns - 1) / 2) * cellSize
 *   y = (row    - (Rows    - 1) / 2) * cellSize
 * Центр сетки совмещён с началом координат. Изометрический вид даёт повёрнутая камера.
 *
 * Половины поля разделены по строкам:
 * Team.Left занимает ряды с большим row (дальняя сторона, +Z), домашний ряд - последний (row = Rows - 1),
 * Team.Right занимает ряды с меньшим row (ближняя сторона, -Z), домашний ряд - первый (row = 0).
 */
public sealed class IsometricGrid {
    private readonly GridConfig _config;
    private readonly Vector2 _origin;

    public int Columns { get; }
    public int Rows { get; }
    public float CellSize { get; }
    public float HalfSize => CellSize * 0.5f;

    public IsometricGrid(GridConfig config) {
        _config = config;
        Columns = config.Columns;
        Rows = config.Rows;
        CellSize = config.CellSize;
        _origin = new Vector2((Columns - 1) * 0.5f * CellSize, (Rows - 1) * 0.5f * CellSize);
    }

    public bool IsInside(GridCoord cell) {
        return cell.Column >= 0 && cell.Column < Columns && cell.Row >= 0 && cell.Row < Rows;
    }

    public Vector2 CellCenter(GridCoord cell) {
        return CellCenter(cell.Column, cell.Row);
    }

    public Vector2 CellCenter(int column, int row) {
        return new Vector2(column * CellSize - _origin.x, row * CellSize - _origin.y);
    }

    /** Клетка, в которой находится точка (ограничивается пределами сетки). */
    public GridCoord WorldToCell(Vector2 groundPosition) {
        var cell = RawCell(groundPosition);
        return new GridCoord(Mathf.Clamp(cell.Column, 0, Columns - 1), Mathf.Clamp(cell.Row, 0, Rows - 1));
    }

    /** Клетка под точкой; false, если точка вне поля. */
    public bool TryWorldToCell(Vector2 groundPosition, out GridCoord cell) {
        cell = RawCell(groundPosition);
        return IsInside(cell);
    }

    private GridCoord RawCell(Vector2 groundPosition) {
        var column = Mathf.FloorToInt((groundPosition.x + _origin.x) / CellSize + 0.5f);
        var row = Mathf.FloorToInt((groundPosition.y + _origin.y) / CellSize + 0.5f);
        return new GridCoord(column, row);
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

    /** Ряд клеток у базы команды: Left — последний ряд (+Z), Right — первый (-Z). */
    public IEnumerable<GridCoord> GetHomeCells(Team team) {
        var row = team == Team.Left ? Rows - 1 : 0;
        for (var column = 0; column < Columns; column++) {
            yield return new GridCoord(column, row);
        }
    }

    /** Все клетки своей половины поля. */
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

    /** Позиция центра базы за домашним краем сетки (по центру ряда). */
    public Vector2 GetBasePosition(Team team, float baseRadius) {
        var outward = team == Team.Left ? Vector2.up : Vector2.down;
        var homeRow = team == Team.Left ? Rows - 1 : 0;
        var homeCenter = new Vector2(0f, CellCenter(0, homeRow).y);
        var edge = homeCenter + outward * HalfSize;
        return edge + outward * (baseRadius + _config.BaseMargin);
    }

    /** Габариты поля на земле (x — мировой X, y — мировой Z). */
    public Rect GetWorldBounds() {
        var min = CellCenter(0, 0) - new Vector2(HalfSize, HalfSize);
        var max = CellCenter(Columns - 1, Rows - 1) + new Vector2(HalfSize, HalfSize);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
