using NaughtyAttributes;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Config/Ability Config")]
public sealed class AbilityConfig : ScriptableObject, EntityConfig {
    public ConfigId id { get; private set; }
    public string displayName;
    [Expandable] public AbilityTrigger trigger;
    [Expandable] public AbilityAction action;

    private void OnValidate() {
        id = ConfigId.ForObject(this);
    }
}