using UnityEngine;

/**
 * Тег юнита (Живое, Механическое, Нежить...). Набор тегов задаётся на UnitConfig,
 * в рантайме копируется в UnitState.Tags, чтобы теги можно было менять во время боя.
 */
[CreateAssetMenu(menuName = "Game/Tags/Unit Tag")]
public sealed class UnitTag : ScriptableObject {
    [SerializeField] private string displayName;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

    public override string ToString() {
        return DisplayName;
    }
}
