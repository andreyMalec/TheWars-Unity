using UnityEngine;

/**
 * Тег трупа (Свежий, Разложившийся, Сожжённый, Замороженный, Заражённый, Механический).
 * Влияет на взаимодействие способностей с трупом: воскрешение, поглощение, переработка.
 */
[CreateAssetMenu(menuName = "Game/Tags/Corpse Tag")]
public sealed class CorpseTag : ScriptableObject {
    [SerializeField] private string displayName;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

    public override string ToString() {
        return DisplayName;
    }
}
