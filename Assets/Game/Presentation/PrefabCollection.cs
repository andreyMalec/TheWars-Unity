using UnityEngine;

[CreateAssetMenu(menuName = "Game/Prefab Collection")]
public class PrefabCollection : ScriptableObject {
    public GameObject hpProgress;
    public GameObject baseHpProgress;

    [Header("Status Effects")]
    public GameObject stun;

    public GameObject sleep;
}