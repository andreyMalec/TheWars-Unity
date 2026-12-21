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
    [Tooltip("Раскладка зданий на базе; пусто — раскладка по умолчанию")]
    public BaseLayoutConfig baseLayout;
    [Header("Phases")]
    [Tooltip("Максимальная длительность фазы боя в секундах (фаза закупки бесконечна, бой запускает игрок)")]
    public int battlePhaseSeconds;
    [Tooltip("Бой заканчивается досрочно, когда база потеряла за бой эту долю максимального здоровья (0.1 = 10%). 0 — значение по умолчанию (10%)")]
    [Range(0f, 1f)] public float battleEndBaseDamage;
}
