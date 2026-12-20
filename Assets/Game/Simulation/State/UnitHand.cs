using System.Collections.Generic;

/** Стопка одинаковых карточек юнита в руке игрока. */
public struct HandEntry {
    public ConfigId UnitConfigId;
    public int Count;
}

/**
 * Рука игрока: купленные, но ещё не выставленные на поле юниты.
 * Карточки одного юнита группируются в одну запись со счётчиком.
 * Version увеличивается при каждом изменении — представление по нему понимает, что нужно перерисоваться.
 */
public sealed class UnitHand {
    private readonly List<HandEntry> _entries = new();

    public IReadOnlyList<HandEntry> Entries => _entries;
    public int Version { get; private set; }
    public bool IsEmpty => _entries.Count == 0;

    public void Add(ConfigId unitConfigId, int count = 1) {
        if (count <= 0) return;

        var index = IndexOf(unitConfigId);
        if (index >= 0) {
            var entry = _entries[index];
            entry.Count += count;
            _entries[index] = entry;
        } else {
            _entries.Add(new HandEntry { UnitConfigId = unitConfigId, Count = count });
        }

        Version++;
    }

    public int CountOf(ConfigId unitConfigId) {
        var index = IndexOf(unitConfigId);
        return index >= 0 ? _entries[index].Count : 0;
    }

    /** Забирает одну карточку юнита из руки. */
    public bool TryTake(ConfigId unitConfigId) {
        var index = IndexOf(unitConfigId);
        if (index < 0) return false;

        var entry = _entries[index];
        entry.Count--;
        if (entry.Count <= 0) {
            _entries.RemoveAt(index);
        } else {
            _entries[index] = entry;
        }

        Version++;
        return true;
    }

    private int IndexOf(ConfigId unitConfigId) {
        for (var i = 0; i < _entries.Count; i++) {
            if (_entries[i].UnitConfigId == unitConfigId) return i;
        }

        return -1;
    }
}
