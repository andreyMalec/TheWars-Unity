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

    [Header("Kill reward / Comeback")]
    [Tooltip("Награда за убийство — доля цены юнита в еде (0 — по умолчанию 1.0)")]
    [Min(0f)] public float killRewardShare;
    [Tooltip("Сила камбэка: множитель = 1 + сила * (богатство жертвы / богатство убийцы - 1). 0 — по умолчанию 0.5")]
    [Min(0f)] public float comebackStrength;
    [Tooltip("Минимальный множитель награды (богатый убивает бедного). 0 — по умолчанию 0.5")]
    [Min(0f)] public float comebackMin;
    [Tooltip("Максимальный множитель награды (бедный убивает богатого). 0 — по умолчанию 2")]
    [Min(0f)] public float comebackMax;
}
