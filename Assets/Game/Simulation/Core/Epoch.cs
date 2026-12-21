using UnityEngine;

[CreateAssetMenu(menuName = "Game/Epoch")]
public class Epoch : ScriptableObject {
    [Tooltip("Название для интерфейса (пусто — имя ассета)")]
    public string displayName;
    public string description;

    public string Name => string.IsNullOrEmpty(displayName) ? name : displayName;
}
