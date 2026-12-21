using System;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

public enum UnitAttackType {
    Melee,
    Ranged
}

public enum EntityType {
    Type1,
    Type2,
    Type3,
    Type4
}

[Flags]
public enum UnitAbility {
    None = 0,
    Shielded = 1,
    Evasive = 2,
    Invisible = 4,
    Tank = 8,
    Flying = 16,
    Parry = 32,
    // Первая атака - крит (200%) и не может быть отменена уклонением/парированием
    Ambush = 64,
    // Урон варьируется в диапазоне chaoticMin..chaoticMax
    Chaotic = 128,
    // Вместо атаки поглощает ближайший труп и лечится
    CorpseEater = 256,
    // +% урона за каждого союзника с этой же способностью
    Legionnaire = 512,
    // При убийстве получает одну из способностей жертвы
    Inspired = 1024,
    // Возвращает % полученного урона атакующему
    Spiky = 2048,
    // Проходя через труп союзника, воскрешает его
    Resurrecter = 4096,
    // После N полученных ударов снимает все отрицательные эффекты
    Carapace = 8192,
    // Доп. урон по целям с низким здоровьем
    Executioner = 16384,
    // Доп. урон по целям с определёнными тегами
    Hunter = 32768,
    // Каждый удар +шанс крита, сбрасывается при крите
    HeavyHitter = 65536,
    // Не умирает, пока не совершит последнюю атаку
    DyingStrike = 131072,
}

[CreateAssetMenu(menuName = "Game/Config/Unit Config")]
public sealed class UnitConfig : ScriptableObject, EntityConfig, TypedEntity {
    public ConfigId id { get; private set; }
    [Tooltip("Название для интерфейса (пусто — имя ассета)")]
    public string displayName;
    [TextArea] public string description;
    public Epoch epoch;
    public EntityType entityType;
    [Tooltip("Юнит только для призыва (SummonAction): не продаётся в казармах, но доступен в Production")]
    public bool summonOnly;
    public UnitAttackType attackType;
    [Tooltip("Цена в еде")]
    public int cost;
    [Tooltip("Дополнительная цена в ресурсах эпох (кремень, бронза...)")]
    public ResourceAmount[] extraCost;
    public int maxHealth;
    public int spawnTicks;
    public float speed;
    public int damage;
    public float attackRangeMelee;
    [ShowIf("_ranged")] public float attackRangeRanged;
    [ShowIf("_ranged")] public bool canAttackWhileWalking;
    [ShowIf("_ranged")] public ProjectileConfig projectileConfig;
    public StatusOnHit[] statusOnHit;

    [Header("Tags")]
    [Tooltip("Теги юнита: Живое, Механическое, Нежить... Влияют на выбор цели и способности")]
    public UnitTag[] tags;

    [Header("Spells")]
    [Tooltip("Спеллы, порождаемые при попадании / по времени / по дистанции")]
    public SpellSpawnTrigger[] spellTriggers;

    [Header("Abilities")]
    [EnumFlags] public UnitAbility abilities;

    [ShowIf("_shielded")] public int shieldHits = 1;
    [ShowIf("_evasive")] public int evadeCharges = 1;
    [ShowIf("_invisible")] public float invisibleDuration = 5f;
    [ShowIf("_parry")] public float parryCooldown = 5f;
    [ShowIf("_parry")] public StatusEffectConfig parryEffect;
    [ShowIf("_flying")] public float flyingHeight = 1f;

    [ShowIf("_chaotic")] [Tooltip("Минимальный множитель урона")] public float chaoticMin = 0f;
    [ShowIf("_chaotic")] [Tooltip("Максимальный множитель урона")] public float chaoticMax = 2f;

    [ShowIf("_corpseEater")] [Range(0f, 1f)] [Tooltip("Лечение за труп, доля MaxHealth")]
    public float corpseEatHeal = 0.25f;

    [ShowIf("_corpseEater")] [Tooltip("Дистанция до трупа (к краю кучи)")]
    public float corpseEatRange = 0.5f;

    [ShowIf("_corpseEater")] [Tooltip("Время поглощения, сек: на это время юнит не атакует")]
    public float corpseEatCooldown = 1.5f;

    [ShowIf("_legionnaire")] [Tooltip("+доля урона за каждого союзника-легионера (0.1 = +10%)")]
    public float legionDamagePerAlly = 0.1f;

    [ShowIf("_spiky")] [Range(0f, 2f)] [Tooltip("Доля полученного урона, возвращаемая атакующему")]
    public float spikyReflect = 0.3f;

    [ShowIf("_resurrecter")] [Range(0.01f, 1f)] [Tooltip("Здоровье воскрешённого, доля MaxHealth")]
    public float resurrectHealth = 0.5f;

    [ShowIf("_resurrecter")] [Tooltip("Дистанция от края юнита до края кучи, на которой он дотягивается до трупа")]
    public float resurrectRange = 1f;

    [ShowIf("_resurrecter")] [Tooltip("Перезарядка воскрешения, сек")]
    public float resurrectCooldown = 5f;

    [ShowIf("_resurrecter")] [Tooltip("Воскрешаются только трупы с одним из тегов (например, Свежий); пусто - любые")]
    public CorpseTag[] resurrectCorpseTags;

    [ShowIf("_carapace")] [Tooltip("Сколько ударов нужно получить, чтобы сбросить отрицательные эффекты")]
    public int carapaceHits = 5;

    [ShowIf("_executioner")] [Range(0f, 1f)] [Tooltip("Порог здоровья цели (доля MaxHealth)")]
    public float executeThreshold = 0.3f;

    [ShowIf("_executioner")] [Tooltip("+доля урона по целям ниже порога")]
    public float executeBonus = 0.5f;

    [ShowIf("_hunter")] [Tooltip("Цели с любым из этих тегов получают доп. урон")]
    public UnitTag[] huntedTags;

    [ShowIf("_hunter")] [Tooltip("+доля урона по добыче")]
    public float hunterBonus = 0.5f;

    [ShowIf("_heavyHitter")] [Range(0f, 1f)] [Tooltip("+шанс крита за каждый удар без крита")]
    public float heavyHitterCritPerHit = 0.05f;

    [ShowIf("_dyingStrike")] [Tooltip("Сколько секунд юнит может ждать последней атаки, прежде чем умереть")]
    public float dyingStrikeMaxSeconds = 3f;

    [Header("Crit")]
    [Range(0f, 1f)] [Tooltip("Базовый шанс критического удара (крит = x2 урона)")]
    public float critChance;

    [Header("Ability Triggers")]
    [Expandable] [Tooltip("Способности по триггерам (стратегии): интервал, порог здоровья, дистанция, по попаданию")]
    public AbilityConfig[] abilityConfigs;

    [Header("Targeting")]
    [Tooltip("Стратегия выбора цели (SO). Если пусто - используется Nearest")]
    public TargetingStrategy targetingStrategy;

    [Header("Targeting Modifiers")]
    [Tooltip("Сначала выбирать цели с этими тегами, если они есть")]
    public UnitTag[] priorityTags;

    [Tooltip("Игнорировать цели с этими тегами")]
    public UnitTag[] excludedTags;

    [Tooltip("Фиксация: не менять цель, пока та не погибнет или не выйдет из радиуса")]
    public bool lockTarget;

    [Header("Baked")]
    [Baked] public Vector2[] collider;

    /**
     * 2 points - left bottom and right top
     */
    [Baked] public Vector2[] colliderBox;

    [Baked] public Vector2 movementCenter;

    [Baked] public UnitAttackTicks attackTicks;

    [Baked] public ConfigId projectileId;
    [Baked] [ShowIf("_ranged")] public Vector2 projectilePosition;
    [Baked] public GameObject prefab;

    private bool _ranged;
    private bool _shielded;
    private bool _evasive;
    private bool _invisible;
    private bool _parry;
    private bool _flying;
    private bool _chaotic;
    private bool _corpseEater;
    private bool _legionnaire;
    private bool _spiky;
    private bool _resurrecter;
    private bool _carapace;
    private bool _executioner;
    private bool _hunter;
    private bool _heavyHitter;
    private bool _dyingStrike;

    public string Name => string.IsNullOrEmpty(displayName) ? name : displayName;

    public bool HasAbility(UnitAbility ability) {
        return (abilities & ability) != 0;
    }

    private void OnValidate() {
        _ranged = attackType == UnitAttackType.Ranged;
        _shielded = (abilities & UnitAbility.Shielded) != 0;
        _evasive = (abilities & UnitAbility.Evasive) != 0;
        _invisible = (abilities & UnitAbility.Invisible) != 0;
        _parry = (abilities & UnitAbility.Parry) != 0;
        _flying = (abilities & UnitAbility.Flying) != 0;
        _chaotic = HasAbility(UnitAbility.Chaotic);
        _corpseEater = HasAbility(UnitAbility.CorpseEater);
        _legionnaire = HasAbility(UnitAbility.Legionnaire);
        _spiky = HasAbility(UnitAbility.Spiky);
        _resurrecter = HasAbility(UnitAbility.Resurrecter);
        _carapace = HasAbility(UnitAbility.Carapace);
        _executioner = HasAbility(UnitAbility.Executioner);
        _hunter = HasAbility(UnitAbility.Hunter);
        _heavyHitter = HasAbility(UnitAbility.HeavyHitter);
        _dyingStrike = HasAbility(UnitAbility.DyingStrike);
        carapaceHits = Mathf.Max(1, carapaceHits);
        chaoticMin = Mathf.Max(0f, chaoticMin);
        chaoticMax = Mathf.Max(chaoticMin, chaoticMax);
        id = ConfigId.ForObject(this);

        if (_ranged) {
            var projId = ConfigId.ForObject(projectileConfig);
            projectileId = projId;
        } else {
            projectileId = default;
        }

        Debug.Log($"UnitConfig {name}[{id}] OnValidate; projectileId={projectileId}");
    }

    public Epoch _epoch => epoch;
    public EntityType _entityType => entityType;
}