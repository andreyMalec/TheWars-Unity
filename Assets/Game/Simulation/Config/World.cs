using System;
using UnityEngine;

[Serializable]
public struct World {
    public float ground;
    [HideInInspector] public GameObject groundObject;
    [Tooltip("Настройки трупов и куч: слияние, пороги размеров, здоровье горы")]
    public CorpseConfig corpseConfig;
    [Tooltip("Изометрическая сетка поля боя (по умолчанию 6x6)")]
    public GridConfig grid;
}
