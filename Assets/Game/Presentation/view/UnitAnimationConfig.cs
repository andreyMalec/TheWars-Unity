using System;
using UnityEngine;

[Serializable]
public struct UnitAnimationConfig {
    public AnimationClip Idle;
    public AnimationClip StandingMeleeAttack;
    public AnimationClip StandingRangedAttack;
    public AnimationClip Walking;
    public AnimationClip WalkingRangedAttack;
    public AnimationClip Death;
}

/**
 * Тайминг атаки для автоматической перенастройки клипа (UnitConfigBaker → BakeConfigs):
 * клип перетаймливается так, чтобы удар (событие Execute) был через execute секунд, а после удара
 * клип длился ещё recovery секунд. Ключи двигаются по времени, их значения не меняются. 0 — как в исходном клипе.
 */
[Serializable]
public struct AttackTiming {
    [Tooltip("Удар (событие Execute) через, сек. 0 — как в исходном клипе")]
    [Min(0f)] public float execute;
    [Tooltip("Восстановление после удара до конца клипа, сек. 0 — как в исходном клипе")]
    [Min(0f)] public float recovery;

    public bool IsSet => execute > 0f || recovery > 0f;
}

[Serializable]
public struct UnitAttackTimings {
    public AttackTiming standingMelee;
    public AttackTiming standingRanged;
    public AttackTiming walkingRanged;
}
