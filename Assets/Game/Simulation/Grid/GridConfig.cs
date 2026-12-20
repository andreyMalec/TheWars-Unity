using System;
using UnityEngine;

[Serializable]
public struct GridConfig {
    [Min(1)] public int columns;
    [Min(1)] public int rows;
    [Tooltip("Размер квадратной клетки на земле в мировых единицах")]
    public float cellSize;
    [Tooltip("Отступ центра базы от внешнего края домашнего ряда клеток")]
    public float baseMargin;

    public const int DefaultColumns = 6;
    public const int DefaultRows = 6;
    public const float DefaultCellSize = 6f;
    public const float DefaultBaseMargin = 2f;

    public int Columns => columns > 0 ? columns : DefaultColumns;
    public int Rows => rows > 0 ? rows : DefaultRows;
    public float CellSize => cellSize > 0f ? cellSize : DefaultCellSize;
    public float BaseMargin => baseMargin > 0f ? baseMargin : DefaultBaseMargin;
}
