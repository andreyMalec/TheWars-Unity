using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/**
 * Генерирует тестовые ассеты для всех статусов и способностей:
 *   Assets/Game/Configs/Generated/{Statuses,Spells,Abilities,Units,Tags}
 * Папка пересоздаётся целиком при каждом запуске; юниты и спеллы регистрируются в Config Database.
 * Тестовые юниты не имеют эпохи, поэтому не попадают в магазин - только в сценарии (F1 -> Тестовый сценарий).
 */
public static class AbilityAssetGenerator {
    public const string Root = "Assets/Game/Configs/Generated";
    private const string DatabasePath = "Assets/Config Database.asset";
    private const string MeleeTemplate = "Assets/Melee Unit.asset";
    private const string RangedTemplate = "Assets/Ranged Unit.asset";
    private const string SpellTemplate = "Assets/Sample Spell.asset";
    private const string ParryEffectPath = "Assets/Parry Effect.asset";
    private const string LivingTagPath = "Assets/Tags/Living.asset";
    private const string FreshTagPath = "Assets/CorpseTags/Fresh.asset";

    private static readonly List<UnitConfig> Units = new();
    private static readonly List<SpellConfig> Spells = new();
    private static readonly Dictionary<string, (StatusEffectType type, int duration)> Expected = new();

    [MenuItem("Tools/TheWars/Generate Ability Test Assets")]
    public static string Generate() {
        Units.Clear();
        Spells.Clear();
        Expected.Clear();

        if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        EnsureFolder(Root);
        foreach (var sub in new[] { "Tags", "Statuses", "Spells", "Abilities", "Units" }) {
            EnsureFolder($"{Root}/{sub}");
        }

        var living = Load<UnitTag>(LivingTagPath);
        var fresh = Load<CorpseTag>(FreshTagPath);
        var parryEffect = Load<StatusEffectConfig>(ParryEffectPath);

        // ---------- Теги ----------
        var oil = Create<UnitTag>("Tags/Oil");
        AssetDatabase.SaveAssets();

        // ---------- Спеллы ----------
        var poisonCloud = Spell("SP Poison Cloud", s => {
            s.duration = 3f;
            s.radius = 2.5f;
            s.damagePerPeriod = 3;
            s.damagePeriodSeconds = 0.5f;
            s.damageSide = AffectSide.Enemies;
        });

        // ---------- Статусы ----------
        var dot = Status("S DOT", StatusEffectType.DamageOverTime, 180, s => {
            s.periodTicks = 30;
            s.damagePerPeriod = 3;
            s.stacking = StackingRule.Stack;
            s.maxStacks = 3;
        });
        var slow = Status("S Slow", StatusEffectType.StatModifier, 120, s => {
            s.stat = StatType.MoveSpeed;
            s.modifierMode = StatModifierMode.MultiplicativePercent;
            s.modifierValue = -0.5f;
        });
        var stun = Status("S Stun", StatusEffectType.Stun, 60);
        var sleep = Status("S Sleep", StatusEffectType.Sleep, 240, s => s.wakesOnDamage = true);
        var fear = Status("S Fear", StatusEffectType.Fear, 120);
        var charm = Status("S Charm", StatusEffectType.Charm, 180);
        var marked = Status("S Marked", StatusEffectType.Marked, 300);
        var confusion = Status("S Confusion", StatusEffectType.Confusion, 240, s => s.chance = 0.7f);
        var breakStatus = Status("S Break", StatusEffectType.Break, 300, s => s.breakAbility = UnitAbility.None);
        var vulnerable = Status("S Vulnerable", StatusEffectType.Vulnerable, 300, s => s.modifierValue = 0.5f);
        var bleed = Status("S Bleed", StatusEffectType.Bleed, 300, s => {
            s.periodTicks = 30;
            s.damagePerPeriod = 3;
        });
        var burning = Status("S Burning", StatusEffectType.Burning, 240, s => {
            s.periodTicks = 30;
            s.damagePerPeriod = 4;
            s.spreadRadius = 6f;
            s.spreadTag = oil;
        });
        var poisoned = Status("S Poisoned", StatusEffectType.Poisoned, 600, s => {
            s.periodTicks = 60;
            s.damagePerPeriod = 2;
            s.deathSpell = poisonCloud;
        });
        var frozen = Status("S Frozen", StatusEffectType.Frozen, 180, s => {
            s.shatterThreshold = 0.15f;
            s.shatterBonus = 0.5f;
        });
        var linked = Status("S Linked", StatusEffectType.Linked, 600, s => s.linkShare = 0.5f);

        // Баффы на себя (Side = Allies)
        var berserkBuff = Buff("S Berserk", StatType.AttackSpeed, 1f, 600);
        var impenetrableBuff = Buff("S Impenetrable", StatType.DamageTaken, -0.5f, 2);
        var rageBuff = Buff("S Rage", StatType.Damage, 0.5f, 600);
        var marauderBuff = Buff("S Marauder", StatType.Damage, 0.2f, 600, StackingRule.Stack, 5);

        var linkField = Spell("SP Link Field", s => {
            s.duration = 0.1f;
            s.radius = 6f;
            s.statusOnStart = new[] { OnHit(linked) };
        });
        var casterBolt = Spell("SP Caster Bolt", s => {
            s.duration = 0.3f;
            s.radius = 2f;
            s.explodeOnExpire = true;
            s.explosionDamage = 15;
            s.explosionSide = AffectSide.Enemies;
        });

        // ---------- Способности (триггер + действие) ----------
        var specialBody = Ability("A SpecialBody",
            Trigger<OnHitAbilityTrigger>(t => t.mode = OnHitTriggerMode.DamageTaken),
            Statuses(AbilityActionTarget.EventEntity, true, poisoned));
        var tricky = Ability("A Tricky",
            Trigger<OnHitAbilityTrigger>(t => {
                t.mode = OnHitTriggerMode.AttackLanded;
                t.hitsRequired = 3;
            }),
            Statuses(AbilityActionTarget.CurrentTarget, false, stun));
        var berserk = Ability("A Berserk",
            Trigger<HealthThresholdAbilityTrigger>(t => {
                t.healthThreshold = 0.3f;
                t.onlyOnce = true;
            }),
            Statuses(AbilityActionTarget.Self, false, berserkBuff));
        var impenetrable = Ability("A Impenetrable",
            Trigger<ConditionAbilityTrigger>(t => {
                t.condition = AbilityCondition.NotAttacking;
                t.recheckSeconds = 0f;
            }),
            Statuses(AbilityActionTarget.Self, false, impenetrableBuff));
        var rage = Ability("A Rage",
            Trigger<EventAbilityTrigger>(t => {
                t.eventKind = AbilityEventKind.AllyDied;
                t.oncePerLife = true;
            }),
            Statuses(AbilityActionTarget.Self, false, rageBuff));
        var marauder = Ability("A Marauder",
            Trigger<EventAbilityTrigger>(t => {
                t.eventKind = AbilityEventKind.CorpseCrossed;
                t.oncePerEntity = true;
            }),
            Statuses(AbilityActionTarget.Self, false, marauderBuff));
        var caster = Ability("A Caster",
            Trigger<OnHitAbilityTrigger>(t => {
                t.mode = OnHitTriggerMode.AttackLanded;
                t.hitsRequired = 2;
            }),
            MakeAction<SpawnSpellAction>(a => {
                a.spell = casterBolt;
                a.aimAtTarget = true;
                a.forwardOffset = 1f;
            }));
        var collision = Ability("A Collision",
            Trigger<ProximityAbilityTrigger>(t => {
                t.mode = ProximityMode.EnemyContact;
                // Милишники начинают бить с ~3.2 м между центрами, поэтому "касание" с запасом
                t.extraDistance = 2.5f;
            }),
            MakeAction<DealDamageAction>(a => a.damage = 5));
        var allyPassing = Ability("A AllyPassing",
            Trigger<ProximityAbilityTrigger>(t => {
                t.mode = ProximityMode.AllyPassing;
                t.extraDistance = 4.5f;
            }),
            MakeAction<HealAction>(a => a.amount = 5));
        var targetChange = Ability("A TargetChange",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.TargetChanged),
            Statuses(AbilityActionTarget.EventEntity, false, marked));
        var killThreshold = Ability("A KillThreshold",
            Trigger<EventAbilityTrigger>(t => {
                t.eventKind = AbilityEventKind.KilledEnemy;
                t.eventsRequired = 1;
            }),
            MakeAction<HealAction>(a => a.amount = 50));
        var corpseAppeared = Ability("A CorpseAppeared",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.AnyDied),
            MakeAction<HealAction>(a => a.amount = 10));
        var enemyAppeared = Ability("A EnemyAppeared",
            Trigger<EventAbilityTrigger>(t => t.eventKind = AbilityEventKind.EnemyAppeared),
            Statuses(AbilityActionTarget.EventEntity, false, marked));
        var alone = Ability("A Alone",
            Trigger<ConditionAbilityTrigger>(t => {
                t.condition = AbilityCondition.Alone;
                t.radius = 0f;
                t.onlyOnBecomeTrue = true;
            }),
            MakeAction<HealAction>(a => a.amount = 30));
        var superiority = Ability("A Superiority",
            Trigger<ConditionAbilityTrigger>(t => {
                t.condition = AbilityCondition.AlliesOutnumber;
                t.radius = 0f;
                t.margin = 1;
                t.onlyOnBecomeTrue = true;
            }),
            MakeAction<AreaDamageAction>(a => {
                a.damage = 5;
                a.radius = 20f;
                a.side = AffectSide.Enemies;
            }));

        // ---------- Юниты ----------
        Unit("U Dummy");
        Unit("U Dummy Oil", u => u.tags = new[] { living, oil });
        Unit("U Archer", null, RangedTemplate);

        Unit("U Ambush", u => u.abilities = UnitAbility.Ambush);
        Unit("U Chaotic", u => u.abilities = UnitAbility.Chaotic);
        Unit("U CorpseEater", u => {
            u.abilities = UnitAbility.CorpseEater;
            u.corpseEatHeal = 0.3f;
            u.corpseEatRange = 1f;
            u.corpseEatCooldown = 1f;
        });
        Unit("U Legionnaire", u => u.abilities = UnitAbility.Legionnaire);
        Unit("U Inspired", u => {
            u.abilities = UnitAbility.Inspired;
            u.damage = 25;
        });
        Unit("U Spiky", u => u.abilities = UnitAbility.Spiky);
        Unit("U Resurrecter", u => {
            u.abilities = UnitAbility.Resurrecter;
            u.resurrectHealth = 0.5f;
            u.resurrectCooldown = 3f;
            u.resurrectCorpseTags = new[] { fresh };
        });
        Unit("U Carapace", u => {
            u.abilities = UnitAbility.Carapace;
            u.carapaceHits = 4;
            u.maxHealth = 200;
        });
        Unit("U Executioner", u => u.abilities = UnitAbility.Executioner);
        Unit("U Hunter", u => {
            u.abilities = UnitAbility.Hunter;
            u.huntedTags = new[] { living };
        });
        Unit("U HeavyHitter", u => {
            u.abilities = UnitAbility.HeavyHitter;
            u.heavyHitterCritPerHit = 0.15f;
        });
        Unit("U DyingStrike", u => u.abilities = UnitAbility.DyingStrike);
        Unit("U Shielded", u => {
            u.abilities = UnitAbility.Shielded;
            u.shieldHits = 3;
        });
        Unit("U Evasive", u => {
            u.abilities = UnitAbility.Evasive;
            u.evadeCharges = 2;
        });
        Unit("U Parry", u => {
            u.abilities = UnitAbility.Parry;
            u.parryCooldown = 3f;
            u.parryEffect = parryEffect;
        });
        Unit("U Defender", u => {
            u.abilities = UnitAbility.Tank;
            u.maxHealth = 200;
        });
        Unit("U Flying", u => u.abilities = UnitAbility.Flying);
        Unit("U Invisible", u => {
            u.abilities = UnitAbility.Invisible;
            u.invisibleDuration = 2f;
        });

        Unit("U Hit DOT", u => u.statusOnHit = new[] { OnHit(dot) });
        Unit("U Hit Slow", u => u.statusOnHit = new[] { OnHit(slow) });
        Unit("U Hit Stun", u => u.statusOnHit = new[] { OnHit(stun, 3) });
        Unit("U Hit Sleep", u => u.statusOnHit = new[] { OnHit(sleep) });
        Unit("U Hit Fear", u => u.statusOnHit = new[] { OnHit(fear) });
        Unit("U Hit Charm", u => u.statusOnHit = new[] { OnHit(charm) });
        Unit("U Hit Marked", u => u.statusOnHit = new[] { OnHit(marked) });
        Unit("U Hit Confusion", u => u.statusOnHit = new[] { OnHit(confusion) });
        Unit("U Hit Break", u => u.statusOnHit = new[] { OnHit(breakStatus) });
        Unit("U Hit Vulnerable", u => u.statusOnHit = new[] { OnHit(vulnerable) });
        Unit("U Hit Bleed", u => u.statusOnHit = new[] { OnHit(bleed) });
        Unit("U Hit Burning", u => u.statusOnHit = new[] { OnHit(burning) });
        Unit("U Hit Poisoned", u => u.statusOnHit = new[] { OnHit(poisoned) });
        Unit("U Hit Frozen", u => u.statusOnHit = new[] { OnHit(frozen) });
        Unit("U Linker", u => u.spellTriggers = new[] {
            new SpellSpawnTrigger { spell = linkField, type = SpellTriggerType.OnHit },
        });

        Unit("U SpecialBody", u => u.abilityConfigs = new[] { specialBody });
        Unit("U Tricky", u => u.abilityConfigs = new[] { tricky });
        Unit("U Berserk", u => u.abilityConfigs = new[] { berserk });
        Unit("U Impenetrable", u => u.abilityConfigs = new[] { impenetrable });
        Unit("U Rage", u => u.abilityConfigs = new[] { rage });
        Unit("U Marauder", u => {
            u.abilityConfigs = new[] { marauder };
            u.maxHealth = 200;
        });
        Unit("U Caster", u => u.abilityConfigs = new[] { caster });
        Unit("U Collision", u => u.abilityConfigs = new[] { collision });
        Unit("U AllyPassing", u => u.abilityConfigs = new[] { allyPassing });
        Unit("U TargetChange", u => u.abilityConfigs = new[] { targetChange });
        Unit("U KillThreshold", u => {
            u.abilityConfigs = new[] { killThreshold };
            u.damage = 25;
        });
        Unit("U CorpseAppeared", u => u.abilityConfigs = new[] { corpseAppeared });
        Unit("U EnemyAppeared", u => u.abilityConfigs = new[] { enemyAppeared });
        Unit("U Alone", u => {
            u.abilityConfigs = new[] { alone };
            u.maxHealth = 200;
        });
        Unit("U Superiority", u => u.abilityConfigs = new[] { superiority });

        RegisterInDatabase();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var problems = VerifyOnDisk();
        var report = $"Сгенерировано: юнитов {Units.Count}, спеллов {Spells.Count}, статусов {Expected.Count} в {Root}" +
                     (problems.Count == 0 ? "; проверка с диска OK" : "; ОШИБКИ: " + string.Join("; ", problems));
        Debug.Log($"[AbilityAssetGenerator] {report}");
        return report;
    }

    /** Перечитывает статусы с диска и сверяет тип/длительность с тем, что задавал генератор. */
    private static List<string> VerifyOnDisk() {
        var problems = new List<string>();
        foreach (var pair in Expected) {
            var path = $"{Root}/Statuses/{pair.Key}.asset";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var status = AssetDatabase.LoadAssetAtPath<StatusEffectConfig>(path);
            if (status == null) {
                problems.Add($"{pair.Key}: нет файла");
            } else if (status.type != pair.Value.type || status.durationTicks != pair.Value.duration) {
                problems.Add($"{pair.Key}: {status.type}/{status.durationTicks} вместо {pair.Value.type}/{pair.Value.duration}");
            }
        }

        return problems;
    }

    // ---------- Помощники ----------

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

    /**
     * Ассет заполняется ДО сохранения: если менять поля после CreateAsset, Unity может
     * переимпортировать файл (особенно после удаления папки) и правки потеряются.
     */
    private static T Create<T>(string relativePath, Action<T> setup = null) where T : ScriptableObject {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.name = relativePath.Substring(relativePath.LastIndexOf('/') + 1);
        setup?.Invoke(asset);
        Validate(asset);
        AssetDatabase.CreateAsset(asset, $"{Root}/{relativePath}.asset");
        return asset;
    }

    /** Вызывает приватный OnValidate (id конфига и служебные флаги ShowIf). */
    private static void Validate(UnityEngine.Object asset) {
        var method = asset.GetType().GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        method?.Invoke(asset, null);
        EditorUtility.SetDirty(asset);
    }

    private static StatusEffectConfig Status(string name, StatusEffectType type, int duration,
        Action<StatusEffectConfig> setup = null) {
        var status = Create<StatusEffectConfig>($"Statuses/{name}", s => {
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
        Expected[status.name] = (type, duration);
        return status;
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

    private static ApplyStatusesAction Statuses(AbilityActionTarget target, bool oncePerTarget,
        params StatusEffectConfig[] statuses) {
        return MakeAction<ApplyStatusesAction>(a => {
            a.target = target;
            a.oncePerTarget = oncePerTarget;
            a.statuses = Array.ConvertAll(statuses, s => OnHit(s));
        });
    }

    private static AbilityConfig Ability(string name, AbilityTrigger trigger, AbilityAction action) {
        trigger.name = $"{name} Trigger";
        action.name = $"{name} Action";
        var ability = Create<AbilityConfig>($"Abilities/{name}", a => {
            a.displayName = name;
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

    private static UnitConfig Unit(string name, Action<UnitConfig> setup = null, string template = MeleeTemplate) {
        var path = $"{Root}/Units/{name}.asset";
        if (!AssetDatabase.CopyAsset(template, path)) throw new Exception($"Не удалось скопировать {template}");
        var unit = Load<UnitConfig>(path);

        // Без эпохи: юнит доступен только по имени (сценарии), в магазин не попадает
        unit.epoch = null;
        unit.abilities = UnitAbility.None;
        unit.statusOnHit = Array.Empty<StatusOnHit>();
        unit.spellTriggers = Array.Empty<SpellSpawnTrigger>();
        unit.abilityConfigs = Array.Empty<AbilityConfig>();
        unit.critChance = 0f;
        setup?.Invoke(unit);
        Validate(unit);
        Units.Add(unit);
        return unit;
    }

    /** Чистит пропавшие ссылки и добавляет сгенерированные юниты/спеллы в Config Database. */
    private static void RegisterInDatabase() {
        var db = Load<ConfigDatabase>(DatabasePath);
        var so = new SerializedObject(db);
        var configs = so.FindProperty("configs");

        AddItems(configs, "UnitConfig", Units);
        AddItems(configs, "SpellConfig", Spells);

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
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == null) {
                list.DeleteArrayElementAtIndex(i);
            }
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
