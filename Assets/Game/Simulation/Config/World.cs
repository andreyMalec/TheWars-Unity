using System;
using UnityEngine;

[Serializable]
public struct World {
    public float ground;
    [HideInInspector] public GameObject groundObject;
    [Tooltip("Настройки трупов и куч: слияние, пороги размеров, здоровье горы")]
    public CorpseConfig corpseConfig;
}