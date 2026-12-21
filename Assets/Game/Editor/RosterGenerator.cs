using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/**
 * Генерирует игровой набор юнитов первых 4 эпох (по 4 на эпоху, казармы Type1..Type4)
 * со своими статусами, заклинаниями и способностями: Assets/Game/Configs/Roster.
 * Папка пересоздаётся целиком; юниты, заклинания и снаряды регистрируются в Config Database.
 * Старые юниты-заглушки (Melee/Ranged/Tank Unit) переводятся в тестовые (без эпохи).
 * Префабы и анимации пока берутся из этих заглушек.
 *
 * Характеристики растут с эпохой: множитель HP и урона ~x1, x1.6, x2.5, x4.
 */
public static class RosterGenerator {
    public const string Root = "Assets/Game/Configs/Roster";
    private const string DatabasePath = "Assets/Config Database.asset";
    private const string MeleeTemplate = "Assets/Melee Unit.asset";
    private const string RangedTemplate = "Assets/Ranged Unit.asset";
    private const string TankTemplate = "Assets/Tank Unit.asset";
    private const string SpellTemplate = "Assets/Sample Spell.asset";
    private const string ArrowTemplate = "Assets/Arrow Projectile.asset";

    private static readonly List<UnitConfig> Units = new();
    private static readonly List<SpellConfig> Spells = new();
    private static readonly List<ProjectileConfig> Projectiles = new();
    private static Epoch[] _epochs;

    [MenuItem("TheWars/Generate Unit Roster")]
    public static void GenerateFromMenu() {
        if (AssetDatabase.IsValidFolder(Root) &&
            !EditorUtility.DisplayDialog("Unit Roster", "Папка Roster будет пересоздана (ручные правки пропадут). Продолжить?",
                "Пересоздать", "Отмена")) {
            return;
        }

        Generate();
    }

    public static string Generate() {
        Units.Clear();
        Spells.Clear();
        Projectiles.Clear();

        var db = Load<ConfigDatabase>(DatabasePath);
        _epochs = System.Linq.Enumerable.ToArray(db.Epoches);
        if (_epochs.Length < 4) throw new Exception("Нужно минимум 4 эпохи в Config Database");

        if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        foreach (var sub in new[] { "Statuses", "Spells", "Abilities", "Units", "Targeting", "Projectiles" }) {
            EnsureFolder($"{Root}/{sub}");
        }

        DemoteDebugUnits();

        var humanoid = Load<UnitTag>("Assets/Tags/Humanoid.asset");
        var living = Load<UnitTag>("Assets/Tags/Living.asset");
        var beast = Load<UnitTag>("Assets/Tags/Beast.asset");
        var big = Load<UnitTag>("Assets/Tags/Big.asset");
        var construct = Load<UnitTag>("Assets/Tags/Construct.asset");
        var mechanical = Load<UnitTag>("Assets/Tags/Mechanical.asset");
        var people = new[] { humanoid, living };

        var strongest = Create<StrongestTargetingStrategy>("Targeting/T Strongest");
        var weakest = Create<WeakestTargetingStrategy>("Targeting/T Weakest");
        var furthest = Create<FurthestTargetingStrategy>("Targeting/T Furthest");

        // ================= Статусы =================
        var packBuff = Buff("S Pack", StatType.Damage, 0.2f, 6);
        var rageBuff = Buff("S Rage", StatType.Damage, 0.4f, 600);
        var totemHaste = Buff("S Totem Haste", StatType.AttackSpeed, 0.2f, 40);
        var blessing = Buff("S Blessing", StatType.DamageTaken, -0.15f, 40);
        var impenetrable = Buff("S Knight Guard", StatType.DamageTaken, -0.4f, 6);
        var marauderBuff = Buff("S Plunder", StatType.Damage, 0.15f, 600, StackingRule.Stack, 5);
        var drumSpeed = Buff("S Drum March", StatType.MoveSpeed, 0.15f, 40);
        var drumFury = Buff("S Drum Fury", StatType.Damage, 0.1f, 40);
        var warCry = Buff("S War Cry", StatType.AttackSpeed, 0.3f, 240);

        var parryStun = Status("S Parry Stun", StatusEffectType.Stun, 36);
        var bleed = Status("S Bleed", StatusEffectType.Bleed, 240, s => {
            s.periodTicks = 30;
            s.damagePerPeriod = 4;
        });
        var linked = Status("S Linked", StatusEffectType.Linked, 300, s => {
            s.linkShare = 0.4f;
            s.side = AffectSide.Allies;
        });
        var vulnerable = Status("S Vulnerable", StatusEffectType.Vulnerable, 180, s => s.modifierValue = 0.25f);
        var fear = Status("S Fear", StatusEffectType.Fear, 60);
        var slow = Status("S Grapeshot Slow", StatusEffectType.StatModifier, 90, s => {
            s.stat = StatType.MoveSpeed;
            s.modifierMode = StatModifierMode.MultiplicativePercent;
            s.modifierValue = -0.4f;
        });

        // ================= Заклинания =================
        var poisonCloud = Spell("SP Plague Cloud", s => {
            s.duration = 3f;
            s.radius = 2.5f;
            s.damagePerPeriod = 6;
            s.damagePeriodSeconds = 0.5f;
            s.damageSide = AffectSide.Enemies;
        });
        var poisoned = Status("S Plague", StatusEffectType.Poisoned, 360, s => {
            s.periodTicks = 60;
            s.damagePerPeriod = 6;
            s.deathSpell = poisonCloud;
        });

        var rageTotem = Spell("SP Rage Totem", s => {
            s.duration = 6f;
            s.radius = 4f;
            s.statusPerPeriod = new[] { OnHit(totemHaste) };
            s.statusPeriodSeconds = 0.5f;
        });
        var blessingAura = Spell("SP Blessing Aura", s => {
            s.duration = 0f;
            s.radius = 5f;
            s.movement = SpellMovementMode.FollowCaster;
            s.statusPerPeriod = new[] { OnHit(blessing) };
            s.statusPeriodSeconds = 0.5f;
        });
        var linkField = Spell("SP Holy Link", s => {
            s.duration = 0.1f;
            s.radius = 5f;
            s.statusOnStart = new[] { OnHit(linked) };
        });
        var healZone = Spell("SP Healing Herbs", s => {
            s.duration = 4f;
            s.radius = 4f;
            s.healPerPeriod = 12;
            s.healPeriodSeconds = 1f;
            s.healSide = AffectSide.Allies;
        });
        var grapeshot = Spell("SP Grapeshot", s => {
            s.duration = 0.1f;
            s.radius = 3f;
            s.explodeOnExpire = true;
            s.explosionDamage = 40;
            s.explosionSide = AffectSide.Enemies;
            s.explosionStatuses = new[] { OnHit(slow) };
        });
        var drumAura = Spell("SP Drum Aura", s => {
            s.duration = 0f;
            s.radius = 5f;
            s.movement = SpellMovementMode.FollowCaster;
            s.statusPerPeriod = new[] { OnHit(drumSpeed), OnHit(drumFury) };
            s.statusPeriodSeconds = 0.5f;
        });
        var warCrySpell = Spell("SP War Cry", s => {
            s.duration = 0.1f;
            s.radius = 6f;
            s.statusOnStart = new[] { OnHit(warCry) };
        });

        // ================= Способности =================
        var pack = Ability("A Pack", "Стая",
            Trigger<ConditionAbilityTrigger>(t => {
                t.condition = AbilityCondition.AlliesOutnumber;
                t.radius = 6f;
                t.margin = 1;
                t.recheckSeconds = 0f;
            }),
            Statuses(AbilityActionTarget.Self, packBuff));
        var rage = Ability("A Rage", "Ярость",
            Trigger<EventAbilityTrigger>(t => {
                t.eventKind = AbilityEventKind.AllyDied;
                t.oncePerLife = true;
            }),
            Statuses(AbilityActionTarget.Self, rageBuff));
        var totem = Ability("A Rage Totem", "Тотем ярости",
            Trigger<IntervalAbilityTrigger>(t => t.intervalSeconds = 8f),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = rageTotem;
                a.aimAtTarget = false;
            }));
        var shamanHeal = Ability("A Shaman Heal", "Целительство",
            Trigger<IntervalAbilityTrigger>(t => t.intervalSeconds = 3f),
            MakeAction<HealAction>(a => {
                a.amount = 15;
                a.target = AbilityActionTarget.MostWoundedAlly;
                a.allyRadius = 8f;
            }));
        var collision = Ability("A Trample", "Топот",
            Trigger<ProximityAbilityTrigger>(t => {
                t.mode = ProximityMode.EnemyContact;
                t.extraDistance = 2.5f;
            }),
            MakeAction<DealDamageAction>(a => a.damage = 10));
        var blessingAbility = Ability("A Blessing", "Благословение",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.BattleStarted),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = blessingAura;
                a.aimAtTarget = false;
            }));
        var holyLink = Ability("A Holy Link", "Священные узы",
            Trigger<IntervalAbilityTrigger>(t => t.intervalSeconds = 10f),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = linkField;
                a.aimAtTarget = false;
            }));
        var knightGuard = Ability("A Knight Guard", "Стойка",
            Trigger<ConditionAbilityTrigger>(t => {
                t.condition = AbilityCondition.NotAttacking;
                t.recheckSeconds = 0f;
            }),
            Statuses(AbilityActionTarget.Self, impenetrable));
        var herbs = Ability("A Healing Herbs", "Целебные травы",
            Trigger<IntervalAbilityTrigger>(t => t.intervalSeconds = 6f),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = healZone;
                a.aimAtTarget = false;
                a.spawnAt = AbilityActionTarget.MostWoundedAlly;
                a.allyRadius = 10f;
            }));
        var plunder = Ability("A Plunder", "Мародёрство",
            Trigger<EventAbilityTrigger>(t => {
                t.eventKind = AbilityEventKind.CorpseCrossed;
                t.oncePerEntity = true;
            }),
            Statuses(AbilityActionTarget.Self, marauderBuff));
        var grapeshotAbility = Ability("A Grapeshot", "Картечь",
            Trigger<OnHitAbilityTrigger>(t => {
                t.mode = OnHitTriggerMode.AttackLanded;
                t.hitsRequired = 1;
            }),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = grapeshot;
                a.aimAtTarget = true;
                a.spawnAt = AbilityActionTarget.CurrentTarget;
            }));
        var grapeshotPush = Ability("A Grapeshot Push", "Отдача картечи",
            Trigger<OnHitAbilityTrigger>(t => {
                t.mode = OnHitTriggerMode.AttackLanded;
                t.hitsRequired = 2;
            }),
            MakeAction<KnockbackAction>(a => {
                a.target = AbilityActionTarget.CurrentTarget;
                a.radius = 0f;
                a.distance = 2.5f;
                a.durationSeconds = 0.25f;
                a.immuneTags = new[] { big };
            }));
        var drum = Ability("A Drum Aura", "Марш",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.BattleStarted),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = drumAura;
                a.aimAtTarget = false;
            }));
        var warCryAbility = Ability("A War Cry", "Боевой клич",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.BattleStarted),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = warCrySpell;
                a.aimAtTarget = false;
            }));

        var bolt = Projectile("P Crossbow Bolt", p => p.pierceCount = 1);

        // ================= 1. Каменный век =================
        Unit("E1 Clubman", "Дубинщик", "Сильнее в стае: пока союзников рядом больше, чем врагов, бьёт больнее.",
            0, EntityType.Type1, MeleeTemplate, u => {
                Stats(u, 100, 12, 5f);
                u.tags = people;
                u.abilityConfigs = new[] { pack, rage };
                Price(u, 10);
            });
        Unit("E1 Slinger", "Пращник", "Камнями валит крупную дичь: бонус по большим целям.",
            0, EntityType.Type2, RangedTemplate, u => {
                Stats(u, 45, 8, 3f, 30f);
                u.tags = people;
                u.abilities = UnitAbility.Hunter;
                u.huntedTags = new[] { big };
                u.hunterBonus = 0.75f;
                u.targetingStrategy = strongest;
                Price(u, 8, (ResourceType.Flint, 3));
            });
        Unit("E1 Mammoth", "Мамонт", "Принимает удары на себя и топчет тех, кто рядом.",
            0, EntityType.Type3, TankTemplate, u => {
                Stats(u, 320, 14, 3.5f);
                u.tags = new[] { beast, living, big };
                u.abilities = UnitAbility.Tank;
                u.abilityConfigs = new[] { collision };
                Price(u, 40);
            });
        Unit("E1 Shaman", "Шаман", "Ставит тотем ярости и лечит самого раненого союзника.",
            0, EntityType.Type4, RangedTemplate, u => {
                Stats(u, 60, 5, 3f, 18f);
                u.tags = people;
                u.abilityConfigs = new[] { totem, shamanHeal };
                Price(u, 15, (ResourceType.Flint, 4));
            });

        // ================= 2. Античность =================
        Unit("E2 Hoplite", "Гоплит", "Щит держит стрелы, парирование оглушает атакующего. Сильнее в строю.",
            1, EntityType.Type1, MeleeTemplate, u => {
                Stats(u, 170, 16, 4.5f);
                u.tags = people;
                u.abilities = UnitAbility.Shielded | UnitAbility.Parry | UnitAbility.Legionnaire;
                u.shieldHits = 3;
                u.parryCooldown = 4f;
                u.parryEffect = parryStun;
                u.legionDamagePerAlly = 0.08f;
                Price(u, 20, (ResourceType.Bronze, 4));
            });
        Unit("E2 Archer", "Лучник", "Стреляет на ходу, выбирает слабых, иногда вызывает кровотечение.",
            1, EntityType.Type2, RangedTemplate, u => {
                Stats(u, 75, 14, 3f, 35f);
                u.tags = people;
                u.canAttackWhileWalking = true;
                u.statusOnHit = new[] { OnHit(bleed, 3) };
                u.targetingStrategy = weakest;
                Price(u, 15, (ResourceType.Flint, 4));
            });
        Unit("E2 Rider", "Всадник", "Прорывается к дальним целям, первый удар — двойной и неотразимый.",
            1, EntityType.Type3, MeleeTemplate, u => {
                Stats(u, 140, 20, 8f);
                u.tags = people;
                u.abilities = UnitAbility.Ambush | UnitAbility.Executioner;
                u.executeThreshold = 0.3f;
                u.executeBonus = 0.5f;
                u.targetingStrategy = furthest;
                Price(u, 30, (ResourceType.Bronze, 3));
            });
        Unit("E2 Priest", "Жрец", "Благословение снижает урон союзникам рядом, узы делят урон между ними.",
            1, EntityType.Type4, RangedTemplate, u => {
                Stats(u, 90, 6, 3f, 18f);
                u.tags = people;
                u.abilityConfigs = new[] { blessingAbility, holyLink };
                Price(u, 20, (ResourceType.Bronze, 3));
            });

        // ================= 3. Средневековье =================
        var militia = Unit("E3 Militia", "Ополченец", "Призывается осадной башней на время боя.",
            2, EntityType.Type1, MeleeTemplate, u => {
                Stats(u, 120, 12, 5f);
                u.tags = people;
                u.summonOnly = true;
                Price(u, 0);
            });
        var summonMilitia = Ability("A Call Militia", "Ополчение",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.BattleStarted),
            MakeAction<SummonAction>(a => {
                a.unit = militia;
                a.count = 2;
                a.distance = 2f;
            }));

        Unit("E3 Knight", "Рыцарь", "Почти неуязвим на подходе, в бою разгоняется до критов.",
            2, EntityType.Type1, MeleeTemplate, u => {
                Stats(u, 300, 25, 4.5f);
                u.tags = people;
                u.abilities = UnitAbility.HeavyHitter;
                u.heavyHitterCritPerHit = 0.1f;
                u.abilityConfigs = new[] { knightGuard };
                Price(u, 30, (ResourceType.Iron, 5));
            });
        Unit("E3 Crossbowman", "Арбалетчик", "Пробивает насквозь, бьёт больнее по крупным и механическим целям.",
            2, EntityType.Type2, RangedTemplate, u => {
                Stats(u, 120, 30, 3f, 35f);
                u.tags = people;
                u.abilities = UnitAbility.Hunter;
                u.huntedTags = new[] { big, mechanical };
                u.hunterBonus = 0.6f;
                u.statusOnHit = new[] { OnHit(vulnerable, 2) };
                u.targetingStrategy = strongest;
                u.projectileConfig = bolt;
                Price(u, 20, (ResourceType.Bronze, 4));
            });
        Unit("E3 Siege Tower", "Осадная башня", "Подвижный щит: стягивает удары, сбрасывает эффекты, приводит ополченцев.",
            2, EntityType.Type3, TankTemplate, u => {
                Stats(u, 650, 15, 2.5f);
                u.tags = new[] { construct, mechanical, big };
                u.abilities = UnitAbility.Tank | UnitAbility.Shielded | UnitAbility.Carapace;
                u.shieldHits = 6;
                u.carapaceHits = 5;
                u.abilityConfigs = new[] { summonMilitia };
                Price(u, 20, (ResourceType.Iron, 6));
            });
        Unit("E3 Plague Doctor", "Чумной лекарь", "Сажает целебные травы у раненых, удары заражают чумой.",
            2, EntityType.Type4, RangedTemplate, u => {
                Stats(u, 150, 10, 3f, 18f);
                u.tags = people;
                u.statusOnHit = new[] { OnHit(poisoned) };
                u.abilityConfigs = new[] { herbs };
                Price(u, 25, (ResourceType.Bronze, 3));
            });

        // ================= 4. Эпоха пороха =================
        Unit("E4 Boarder", "Абордажник", "Крадёт способности убитых и звереет, проходя по трупам.",
            3, EntityType.Type1, MeleeTemplate, u => {
                Stats(u, 420, 40, 5.5f);
                u.tags = people;
                u.abilities = UnitAbility.Inspired;
                u.abilityConfigs = new[] { plunder };
                Price(u, 30, (ResourceType.Iron, 3));
            });
        Unit("E4 Musketeer", "Мушкетёр", "Тяжёлый залп добивает раненых и обращает врагов в бегство.",
            3, EntityType.Type2, RangedTemplate, u => {
                Stats(u, 200, 70, 3f, 40f);
                u.tags = people;
                u.abilities = UnitAbility.Executioner;
                u.executeThreshold = 0.3f;
                u.executeBonus = 0.5f;
                u.statusOnHit = new[] { OnHit(fear, 3) };
                Price(u, 25, (ResourceType.Saltpeter, 4));
            });
        Unit("E4 Grapeshot Gun", "Картечница", "Бьёт картечью по площади, замедляет и отбрасывает (кроме крупных).",
            3, EntityType.Type3, RangedTemplate, u => {
                Stats(u, 600, 25, 3f, 18f);
                u.tags = new[] { mechanical, big };
                u.abilityConfigs = new[] { grapeshotAbility, grapeshotPush };
                Price(u, 20, (ResourceType.Saltpeter, 5), (ResourceType.Iron, 4));
            });
        Unit("E4 Drummer", "Барабанщик", "Марш ускоряет и злит союзников рядом, боевой клич в начале боя.",
            3, EntityType.Type4, RangedTemplate, u => {
                Stats(u, 250, 10, 3.5f, 15f);
                u.tags = people;
                u.abilityConfigs = new[] { drum, warCryAbility };
                Price(u, 25, (ResourceType.Iron, 2));
            });

        RegisterInDatabase(db);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var report = $"Ростер: юнитов {Units.Count}, заклинаний {Spells.Count}, снарядов {Projectiles.Count} в {Root}";
        Debug.Log($"[RosterGenerator] {report}");
        return report;
    }

    // ---------- Юниты ----------

    private static void Stats(UnitConfig u, int health, int damage, float speed, float range = 0f) {
        u.maxHealth = health;
        u.damage = damage;
        u.speed = speed;
        if (range > 0f) u.attackRangeRanged = range;
    }

    private static void Price(UnitConfig u, int food, params (ResourceType type, int amount)[] extra) {
        u.cost = food;
        u.extraCost = Array.ConvertAll(extra, e => new ResourceAmount(e.type, e.amount));
    }

    private static UnitConfig Unit(string file, string displayName, string description, int epoch, EntityType type,
        string template, Action<UnitConfig> setup) {
        var path = $"{Root}/Units/{file}.asset";
        if (!AssetDatabase.CopyAsset(template, path)) throw new Exception($"Не удалось скопировать {template}");
        var unit = Load<UnitConfig>(path);

        unit.displayName = displayName;
        unit.description = description;
        unit.epoch = _epochs[epoch];
        unit.entityType = type;
        unit.summonOnly = false;
        unit.abilities = UnitAbility.None;
        unit.statusOnHit = Array.Empty<StatusOnHit>();
        unit.spellTriggers = Array.Empty<SpellSpawnTrigger>();
        unit.abilityConfigs = Array.Empty<AbilityConfig>();
        unit.huntedTags = Array.Empty<UnitTag>();
        unit.priorityTags = Array.Empty<UnitTag>();
        unit.excludedTags = Array.Empty<UnitTag>();
        unit.targetingStrategy = null;
        unit.critChance = 0f;
        unit.extraCost = Array.Empty<ResourceAmount>();
        setup(unit);
        Validate(unit);
        Units.Add(unit);
        return unit;
    }

    /** Заглушки, на которых раньше стояли эпохи, становятся тестовыми (без эпохи). */
    private static void DemoteDebugUnits() {
        foreach (var path in new[] { MeleeTemplate, RangedTemplate, TankTemplate }) {
            var unit = Load<UnitConfig>(path);
            if (unit.epoch == null) continue;
            unit.epoch = null;
            EditorUtility.SetDirty(unit);
        }
    }

    private static ProjectileConfig Projectile(string name, Action<ProjectileConfig> setup) {
        var path = $"{Root}/Projectiles/{name}.asset";
        if (!AssetDatabase.CopyAsset(ArrowTemplate, path)) throw new Exception($"Не удалось скопировать {ArrowTemplate}");
        var projectile = Load<ProjectileConfig>(path);
        setup(projectile);
        Validate(projectile);
        Projectiles.Add(projectile);
        return projectile;
    }

    // ---------- Помощники (как в AbilityAssetGenerator) ----------

    private static T Load<T>(string path) where T : UnityEngine.Object {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new Exception($"Не найден ассет {path}");
        return asset;
    }

    private static void EnsureFolder(string path) {
        if (AssetDatabase.IsValidFolder(path)) return;
        var slash = path.LastIndexOf('/');
        var parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }

    private static T Create<T>(string relativePath, Action<T> setup = null) where T : ScriptableObject {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.name = relativePath.Substring(relativePath.LastIndexOf('/') + 1);
        setup?.Invoke(asset);
        Validate(asset);
        AssetDatabase.CreateAsset(asset, $"{Root}/{relativePath}.asset");
        return asset;
    }

    private static void Validate(UnityEngine.Object asset) {
        var method = asset.GetType().GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        method?.Invoke(asset, null);
        EditorUtility.SetDirty(asset);
    }

    private static StatusEffectConfig Status(string name, StatusEffectType type, int duration,
        Action<StatusEffectConfig> setup = null) {
        return Create<StatusEffectConfig>($"Statuses/{name}", s => {
            s.type = type;
            s.durationTicks = duration;
            s.stacking = StackingRule.Refresh;
            s.maxStacks = 1;
            s.side = AffectSide.Enemies;
            s.flags = type switch {
                StatusEffectType.Stun or StatusEffectType.Sleep => StatusFlags.BlockMovement | StatusFlags.BlockAttack,
                StatusEffectType.Fear => StatusFlags.BlockAttack,
                StatusEffectType.Frozen => StatusFlags.BlockMovement,
                _ => StatusFlags.None,
            };
            setup?.Invoke(s);
        });
    }

    private static StatusEffectConfig Buff(string name, StatType stat, float value, int duration,
        StackingRule stacking = StackingRule.Refresh, int maxStacks = 1) {
        return Status(name, StatusEffectType.StatModifier, duration, s => {
            s.stat = stat;
            s.modifierMode = StatModifierMode.AdditivePercent;
            s.modifierValue = value;
            s.stacking = stacking;
            s.maxStacks = maxStacks;
            s.side = AffectSide.Allies;
        });
    }

    private static StatusOnHit OnHit(StatusEffectConfig status, int hitsToProc = 1) {
        return new StatusOnHit { status = status, durationTicks = 0, hitsToProc = hitsToProc };
    }

    private static SpellConfig Spell(string name, Action<SpellConfig> setup) {
        var path = $"{Root}/Spells/{name}.asset";
        if (!AssetDatabase.CopyAsset(SpellTemplate, path)) throw new Exception($"Не удалось скопировать {SpellTemplate}");
        var spell = Load<SpellConfig>(path);
        spell.movement = SpellMovementMode.Stationary;
        spell.scaleCurve = AnimationCurve.Constant(0f, 1f, 1f);
        spell.damagePerPeriod = 0;
        spell.healPerPeriod = 0;
        spell.explodeOnExpire = false;
        spell.explosionDamage = 0;
        spell.statusOnStart = Array.Empty<StatusOnHit>();
        spell.statusPerPeriod = Array.Empty<StatusOnHit>();
        spell.explosionStatuses = Array.Empty<StatusOnHit>();
        spell.blockMovement = false;
        setup(spell);
        Validate(spell);
        Spells.Add(spell);
        return spell;
    }

    private static T Trigger<T>(Action<T> setup) where T : AbilityTrigger {
        var trigger = ScriptableObject.CreateInstance<T>();
        setup(trigger);
        return trigger;
    }

    private static T MakeAction<T>(Action<T> setup) where T : AbilityAction {
        var action = ScriptableObject.CreateInstance<T>();
        setup(action);
        return action;
    }

    private static ApplyStatusesAction Statuses(AbilityActionTarget target, params StatusEffectConfig[] statuses) {
        return MakeAction<ApplyStatusesAction>(a => {
            a.target = target;
            a.statuses = Array.ConvertAll(statuses, s => OnHit(s));
        });
    }

    private static AbilityConfig Ability(string name, string displayName, AbilityTrigger trigger, AbilityAction action) {
        trigger.name = $"{name} Trigger";
        action.name = $"{name} Action";
        var ability = Create<AbilityConfig>($"Abilities/{name}", a => {
            a.displayName = displayName;
            a.trigger = trigger;
            a.action = action;
        });
        AssetDatabase.AddObjectToAsset(trigger, ability);
        AssetDatabase.AddObjectToAsset(action, ability);
        EditorUtility.SetDirty(ability);
        EditorUtility.SetDirty(trigger);
        EditorUtility.SetDirty(action);
        return ability;
    }

    private static void RegisterInDatabase(ConfigDatabase db) {
        var so = new SerializedObject(db);
        var configs = so.FindProperty("configs");
        AddItems(configs, "UnitConfig", Units);
        AddItems(configs, "SpellConfig", Spells);
        AddItems(configs, "ProjectileConfig", Projectiles);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(db);
        db.RebuildCache();
    }

    private static void AddItems<T>(SerializedProperty configs, string typeName, List<T> items) where T : ScriptableObject {
        SerializedProperty entry = null;
        for (var i = 0; i < configs.arraySize; i++) {
            var candidate = configs.GetArrayElementAtIndex(i);
            if (candidate.FindPropertyRelative("type").stringValue == typeName) {
                entry = candidate;
                break;
            }
        }

        if (entry == null) {
            configs.InsertArrayElementAtIndex(configs.arraySize);
            entry = configs.GetArrayElementAtIndex(configs.arraySize - 1);
            entry.FindPropertyRelative("type").stringValue = typeName;
            entry.FindPropertyRelative("items").arraySize = 0;
        }

        var list = entry.FindPropertyRelative("items");
        for (var i = list.arraySize - 1; i >= 0; i--) {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == null) list.DeleteArrayElementAtIndex(i);
        }

        foreach (var item in items) {
            var exists = false;
            for (var i = 0; i < list.arraySize; i++) {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) {
                    exists = true;
                    break;
                }
            }

            if (exists) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
        }
    }
}
