using System.Collections.Generic;
using UnityEngine;

/**
 * Рантайм-раскладка зданий базы: поиск конфигов и геометрия сетки.
 * Координаты задаются относительно центра базы, для правой команды зеркалятся (как слоты турелей).
 */
public sealed class BaseLayout {
    private readonly List<BuildingConfig> _buildings = new();
    private readonly Dictionary<ConfigId, BuildingConfig> _byId = new();

    public BaseLayoutConfig Config { get; }
    public IReadOnlyList<BuildingConfig> Buildings => _buildings;
    public int Columns => Mathf.Max(1, Config.columns);
    public int Rows => Mathf.Max(1, Config.rows);
    public float CellSize => Config.cellSize > 0f ? Config.cellSize : 4f;
    public float Pitch => CellSize + Mathf.Max(0f, Config.spacing);

    public BaseLayout(BaseLayoutConfig config, IReadOnlyList<Epoch> epochs = null) {
        Config = config != null ? config : BaseLayoutConfig.CreateDefault(epochs);
        var source = Config.buildings;
        if (source == null) return;

        for (var i = 0; i < source.Length; i++) {
            var building = source[i];
            if (building == null) continue;
            _buildings.Add(building);
            _byId[building.id] = building;
        }
    }

    public BuildingConfig Find(ConfigId id) {
        return _byId.TryGetValue(id, out var config) ? config : null;
    }

    public BuildingConfig FindFirst(BuildingKind kind) {
        for (var i = 0; i < _buildings.Count; i++) {
            if (_buildings[i].kind == kind) return _buildings[i];
        }

        return null;
    }

    public BuildingConfig FindUnitBuilding(EntityType type) {
        for (var i = 0; i < _buildings.Count; i++) {
            var building = _buildings[i];
            if (building.kind == BuildingKind.Units && building.unitType == type) return building;
        }

        return null;
    }

    public Vector2 LocalCellCenter(Vector2Int cell) {
        return Config.offset + new Vector2(
            (cell.x - (Columns - 1) * 0.5f) * Pitch,
            (cell.y - (Rows - 1) * 0.5f) * Pitch);
    }

    public Vector2 ToWorld(BaseState baseState, Vector2 local) {
        Vector2 origin = baseState.Position;
        return baseState.Team == Team.Right ? origin - local : origin + local;
    }

    public Vector2 CellCenter(BaseState baseState, Vector2Int cell) {
        return ToWorld(baseState, LocalCellCenter(cell));
    }

    public Vector2 BuildingCenter(BaseState baseState, BuildingConfig config) {
        return config.kind == BuildingKind.Bonus
            ? ToWorld(baseState, config.bonusPosition)
            : CellCenter(baseState, config.cell);
    }

    public bool Contains(BaseState baseState, BuildingConfig config, Vector2 point) {
        var center = BuildingCenter(baseState, config);
        var half = CellSize * 0.5f;
        return Mathf.Abs(point.x - center.x) <= half && Mathf.Abs(point.y - center.y) <= half;
    }

    /** Габариты сетки и бонусных зданий на земле. */
    public Rect GetBounds(BaseState baseState) {
        var half = CellSize * 0.5f;
        var min = new Vector2(float.MaxValue, float.MaxValue);
        var max = new Vector2(float.MinValue, float.MinValue);

        void Add(Vector2 center) {
            min = Vector2.Min(min, center - new Vector2(half, half));
            max = Vector2.Max(max, center + new Vector2(half, half));
        }

        Add(CellCenter(baseState, new Vector2Int(0, 0)));
        Add(CellCenter(baseState, new Vector2Int(Columns - 1, Rows - 1)));
        for (var i = 0; i < _buildings.Count; i++) {
            if (_buildings[i].kind == BuildingKind.Bonus) Add(BuildingCenter(baseState, _buildings[i]));
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
