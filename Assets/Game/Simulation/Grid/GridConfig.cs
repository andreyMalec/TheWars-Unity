using System;
using UnityEngine;

[Serializable]
public struct GridConfig {
    [Min(1)] public int columns;
    [Min(1)] public int rows;
    [Tooltip("Полная ширина изометрической клетки (ромба) в мировых единицах")]
    public float cellWidth;
    [Tooltip("Полная высота изометрической клетки (ромба) в мировых единицах")]
    public float cellHeight;
    [Tooltip("Отступ центра базы от внешнего края домашнего ряда клеток")]
    public float baseMargin;

    public const int DefaultColumns = 6;
    public const int DefaultRows = 6;
    public const float DefaultCellWidth = 8f;
    public const float DefaultCellHeight = 4f;
    public const float DefaultBaseMargin = 2f;

    public int Columns => columns > 0 ? columns : DefaultColumns;
    public int Rows => rows > 0 ? rows : DefaultRows;
    public float CellWidth => cellWidth > 0f ? cellWidth : DefaultCellWidth;
    public float CellHeight => cellHeight > 0f ? cellHeight : DefaultCellHeight;
    public float BaseMargin => baseMargin > 0f ? baseMargin : DefaultBaseMargin;
}
