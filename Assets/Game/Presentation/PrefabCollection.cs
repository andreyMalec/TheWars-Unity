using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Prefab Collection")]
public class PrefabCollection : ScriptableObject {
    public GameObject hpProgress;
    public GameObject baseHpProgress;

    [Header("Status Effects")]
    [SerializeField] public Dictionary<StatusEffectType, GameObject> statusEffects = new();

    [Header("Hit Negate")]
    [SerializeField] public Dictionary<HitNegateReason, GameObject> hitNegates = new();
}