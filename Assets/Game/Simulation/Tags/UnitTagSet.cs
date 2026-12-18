using System.Collections.Generic;

/**
 * Рантайм-набор тегов юнита. Изначально берётся из UnitConfig, но может меняться
 * (например, "Призванное" для призванных юнитов или теги, которые снимает способность).
 */
public sealed class UnitTagSet {
    private readonly List<UnitTag> _tags = new();

    public IReadOnlyList<UnitTag> Tags => _tags;

    public void Set(UnitTag[] tags) {
        _tags.Clear();
        if (tags == null) return;

        for (var i = 0; i < tags.Length; i++) {
            var tag = tags[i];
            if (tag == null || _tags.Contains(tag)) continue;
            _tags.Add(tag);
        }
    }

    public bool Has(UnitTag tag) {
        return tag != null && _tags.Contains(tag);
    }

    public bool HasAny(UnitTag[] tags) {
        if (tags == null || tags.Length == 0) return false;

        for (var i = 0; i < tags.Length; i++) {
            if (Has(tags[i])) return true;
        }

        return false;
    }

    public bool HasAll(UnitTag[] tags) {
        if (tags == null || tags.Length == 0) return false;

        for (var i = 0; i < tags.Length; i++) {
            if (!Has(tags[i])) return false;
        }

        return true;
    }

    public void Add(UnitTag tag) {
        if (tag == null || _tags.Contains(tag)) return;
        _tags.Add(tag);
    }

    public void AddRange(IReadOnlyList<UnitTag> tags) {
        if (tags == null) return;
        for (var i = 0; i < tags.Count; i++) {
            Add(tags[i]);
        }
    }

    public void RemoveRange(IReadOnlyList<UnitTag> tags) {
        if (tags == null) return;
        for (var i = 0; i < tags.Count; i++) {
            Remove(tags[i]);
        }
    }

    public bool Remove(UnitTag tag) {
        return tag != null && _tags.Remove(tag);
    }
}
