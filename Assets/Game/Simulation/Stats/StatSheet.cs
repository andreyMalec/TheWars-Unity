using System.Collections.Generic;
using UnityEngine;

public sealed class StatSheet {
    private readonly Dictionary<StatType, float> _baseValues = new();
    private readonly List<StatModifier> _modifiers = new();

    public void SetBase(StatType stat, float value) {
        _baseValues[stat] = value;
    }

    public float GetBase(StatType stat) {
        return _baseValues.TryGetValue(stat, out var value) ? value : 0f;
    }

    public float Get(StatType stat) {
        var value = GetBase(stat);
        var flat = 0f;
        var additivePercent = 0f;
        var multiplier = 1f;

        for (var i = 0; i < _modifiers.Count; i++) {
            var modifier = _modifiers[i];
            if (modifier.Stat != stat) continue;

            switch (modifier.Mode) {
                case StatModifierMode.Flat:
                    flat += modifier.Value;
                    break;
                case StatModifierMode.AdditivePercent:
                    additivePercent += modifier.Value;
                    break;
                case StatModifierMode.MultiplicativePercent:
                    multiplier *= 1f + modifier.Value;
                    break;
            }
        }

        return Mathf.Max(0f, (value + flat) * (1f + additivePercent) * multiplier);
    }

    public void AddModifier(in StatModifier modifier) {
        _modifiers.Add(modifier);
    }

    public void ClearModifiers() {
        _modifiers.Clear();
    }

    public void RemoveModifiers(StatModifierSource source) {
        for (var i = _modifiers.Count - 1; i >= 0; i--) {
            if (_modifiers[i].Source == source) {
                _modifiers.RemoveAt(i);
            }
        }
    }
}
