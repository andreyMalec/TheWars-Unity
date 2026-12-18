using System.Collections.Generic;

/**
 * Рантайм-набор тегов трупа. Бессрочных тегов у трупа нет: при смерти юнита
 * набирается стартовый набор (Свежий или Механический), дальше его могут менять способности.
 */
public sealed class CorpseTagSet {
    private readonly List<CorpseTag> _tags = new();

    public IReadOnlyList<CorpseTag> Tags => _tags;

    public void Set(CorpseTag[] tags) {
        _tags.Clear();
        if (tags == null) return;

        for (var i = 0; i < tags.Length; i++) {
            Add(tags[i]);
        }
    }

    public bool Has(CorpseTag tag) {
        return tag != null && _tags.Contains(tag);
    }

    public bool HasAny(CorpseTag[] tags) {
        if (tags == null || tags.Length == 0) return false;

        for (var i = 0; i < tags.Length; i++) {
            if (Has(tags[i])) return true;
        }

        return false;
    }

    public bool HasAll(CorpseTag[] tags) {
        if (tags == null || tags.Length == 0) return false;

        for (var i = 0; i < tags.Length; i++) {
            if (!Has(tags[i])) return false;
        }

        return true;
    }

    public void Add(CorpseTag tag) {
        if (tag == null || _tags.Contains(tag)) return;
        _tags.Add(tag);
    }

    public void AddRange(IReadOnlyList<CorpseTag> tags) {
        if (tags == null) return;
        for (var i = 0; i < tags.Count; i++) {
            Add(tags[i]);
        }
    }

    public void Remove(CorpseTag tag) {
        if (tag == null) return;
        _tags.Remove(tag);
    }

    public void Clear() {
        _tags.Clear();
    }
}
