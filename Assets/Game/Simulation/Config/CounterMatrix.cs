using System;
using System.Collections.Generic;
using UnityEngine;

/**
 * Таблица контр: насколько юнит A сильнее юнита B при равной стоимости групп.
 * Score в [-1, 1]: +1 — группа A уничтожает группу B без потерь, -1 — наоборот, 0 — на равных.
 * Заполняется в редакторе симуляцией боёв (TheWars/Build Counter Matrix); ИИ по ней выбирает,
 * кого покупать против армии противника. После изменения ростера таблицу нужно пересобрать.
 */
[CreateAssetMenu(menuName = "Game/Config/Counter Matrix")]
public sealed class CounterMatrix : ScriptableObject {
    [Serializable]
    public struct Entry {
        public UnitConfig attacker;
        public UnitConfig defender;
        [Range(-1f, 1f)] public float score;
    }

    public List<Entry> entries = new();

    [NonSerialized] private Dictionary<(ulong, ulong), float> _lookup;

    /** Сила a против b (0, если пары нет в таблице). Таблица антисимметрична: Score(b, a) = -Score(a, b). */
    public float Score(UnitConfig a, UnitConfig b) {
        if (a == null || b == null || a == b) return 0f;
        if (_lookup == null) Build();
        if (_lookup.TryGetValue((a.id.Value, b.id.Value), out var score)) return score;
        return _lookup.TryGetValue((b.id.Value, a.id.Value), out score) ? -score : 0f;
    }

    public void Build() {
        _lookup = new Dictionary<(ulong, ulong), float>();
        foreach (var entry in entries) {
            if (entry.attacker == null || entry.defender == null) continue;
            _lookup[(entry.attacker.id.Value, entry.defender.id.Value)] = entry.score;
        }
    }

    private void OnValidate() {
        _lookup = null;
    }
}
