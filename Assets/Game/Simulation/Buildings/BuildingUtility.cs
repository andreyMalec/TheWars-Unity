using UnityEngine;

/** Правила зданий: видимость, суммарные бонусы и их применение к юнитам и турелям. */
public static class BuildingUtility {
    // ---------- Эпохи ----------

    public static int EpochIndex(Frame fr, Epoch epoch) {
        return epoch == null ? -1 : fr.Epoches().IndexOf(epoch);
    }

    /** Достигнута ли эпоха required (пусто или неизвестная эпоха — без ограничения). */
    public static bool IsEpochReached(Frame fr, BaseState baseState, Epoch required) {
        if (required == null) return true;
        var requiredIndex = EpochIndex(fr, required);
        return requiredIndex < 0 || EpochIndex(fr, baseState.Epoch) >= requiredIndex;
    }

    // ---------- Состояние ----------

    public static BuildingState StateOf(BaseState baseState, BuildingConfig config) {
        return baseState.FindBuilding(config.id) ?? BuildingState.Empty;
    }

    /** Здание существует в текущей эпохе базы (иначе его место скрыто). */
    public static bool IsVisible(Frame fr, BaseState baseState, BuildingConfig config) {
        var current = EpochIndex(fr, baseState.Epoch);
        if (config.availableFromEpoch != null) {
            var from = EpochIndex(fr, config.availableFromEpoch);
            if (from >= 0 && current < from) return false;
        }

        if (config.availableUntilEpoch != null) {
            var until = EpochIndex(fr, config.availableUntilEpoch);
            if (until >= 0 && current > until) return false;
        }

        // Казарма без юнита своего типа в текущей эпохе скрыта
        if (config.kind == BuildingKind.Units && baseState.Epoch != null &&
            fr.FindConfig<UnitConfig>(baseState.Epoch, config.unitType) == null) {
            return false;
        }

        return true;
    }

    /** Построено и видно в текущей эпохе: только такие здания работают. */
    public static bool IsActive(Frame fr, BaseState baseState, BuildingConfig config) {
        return config != null && StateOf(baseState, config).IsBuilt && IsVisible(fr, baseState, config);
    }

    public static bool IsActive(Frame fr, BaseState baseState, BuildingKind kind) {
        return IsActive(fr, baseState, fr.Layout.FindFirst(kind));
    }

    /** Бонусное здание можно заказать: архитектор построен и достаточного тира. */
    public static bool CanOrderBonus(Frame fr, BaseState baseState, BuildingConfig config) {
        var architect = fr.Layout.FindFirst(BuildingKind.Architect);
        if (architect == null) return true;
        if (!IsActive(fr, baseState, architect)) return false;
        return StateOf(baseState, architect).DisplayTier(architect) >= config.requiredArchitectTier;
    }

    /**
     * Найм юнита разрешён: его казарма построена и прокачана до его эпохи — нанимает ровно его
     * (юниты без эпохи — без ограничений; без казармы — по эпохе базы).
     */
    public static bool CanHire(Frame fr, BaseState baseState, UnitConfig unit) {
        if (unit == null) return false;
        if (unit.epoch == null) return true;
        var building = fr.Layout.FindUnitBuilding(unit.entityType);
        if (building == null) return IsEpochReached(fr, baseState, unit.epoch);
        return IsActive(fr, baseState, building) && HiredUnit(fr, baseState, building) == unit;
    }

    /** Турели и слоты доступны, только если построена мастерская башен (если она есть в раскладке). */
    public static bool TowersReady(Frame fr, BaseState baseState) {
        var towers = fr.Layout.FindFirst(BuildingKind.Towers);
        return towers == null || IsActive(fr, baseState, towers);
    }

    /**
     * Юнит, которого нанимает казарма. Новый юнит эпохи открывается не сменой эпохи базы, а прокачкой
     * казармы: первым тиром, который требует эту эпоху. До тех пор казарма нанимает юнита прошлой эпохи.
     */
    public static UnitConfig HiredUnit(Frame fr, BaseState baseState, BuildingConfig building) {
        if (building == null || building.kind != BuildingKind.Units || baseState.Epoch == null) return null;
        var epochs = fr.Epoches();
        var current = EpochIndex(fr, baseState.Epoch);
        var unlocked = Mathf.Min(UnlockedEpochIndex(fr, baseState, building), current);
        for (var e = unlocked; e >= 0; e--) {
            var unit = fr.FindConfig<UnitConfig>(epochs[e], building.unitType);
            if (unit != null) return unit;
        }

        // Тип появляется позже прокачанной эпохи (казарму построили, когда он уже был) — самый ранний доступный
        for (var e = unlocked + 1; e <= current; e++) {
            var unit = fr.FindConfig<UnitConfig>(epochs[e], building.unitType);
            if (unit != null) return unit;
        }

        return null;
    }

    /** До какой эпохи прокачана казарма: самая поздняя requiredEpoch среди построенных тиров. */
    public static int UnlockedEpochIndex(Frame fr, BaseState baseState, BuildingConfig building) {
        var unlocked = Mathf.Max(0, EpochIndex(fr, building.availableFromEpoch));
        var state = StateOf(baseState, building);
        if (!state.IsBuilt || building.tiers == null) return unlocked;
        var last = Mathf.Min(state.Tier, building.tiers.Length - 1);
        for (var t = 0; t <= last; t++) {
            unlocked = Mathf.Max(unlocked, EpochIndex(fr, building.tiers[t].requiredEpoch));
        }

        return unlocked;
    }

    /** Юнит, которого откроет тир tier казармы (null — тир нового юнита не открывает). */
    public static UnitConfig UnitUnlockedByTier(Frame fr, BaseState baseState, BuildingConfig building, int tier) {
        if (building == null || building.kind != BuildingKind.Units || building.tiers == null) return null;
        if (tier < 0 || tier >= building.tiers.Length) return null;
        var epoch = building.tiers[tier].requiredEpoch;
        if (epoch == null || EpochIndex(fr, epoch) <= UnlockedEpochIndex(fr, baseState, building)) return null;
        return fr.FindConfig<UnitConfig>(epoch, building.unitType);
    }

    // ---------- Бонусы ----------

    /** Бонус здания: сумма построенных тиров и выбранной специализации. */
    public static BuildingBonus TotalBonus(BuildingConfig config, BuildingState state) {
        var bonus = default(BuildingBonus);
        if (state == null || !state.IsBuilt || config.tiers == null) return bonus;

        var last = Mathf.Min(state.Tier, config.tiers.Length - 1);
        for (var i = 0; i <= last; i++) {
            bonus += config.tiers[i].bonus;
        }

        if (state.IsSpecialized && config.specializations != null &&
            state.Specialization < config.specializations.Length) {
            bonus += config.specializations[state.Specialization].bonus;
        }

        return bonus;
    }

    /** Бонус юнитам типа: своя казарма + бонусные здания. */
    public static BuildingBonus UnitBonus(Frame fr, BaseState baseState, EntityType type) {
        var bonus = default(BuildingBonus);
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var config = buildings[i];
            var applies = config.kind == BuildingKind.Bonus ||
                          (config.kind == BuildingKind.Units && config.unitType == type);
            if (!applies || !IsActive(fr, baseState, config)) continue;
            bonus += TotalBonus(config, StateOf(baseState, config));
        }

        return bonus;
    }

    /** Источники бонуса юнитам типа (для интерфейса): своя казарма и бонусные здания с ненулевым бонусом. */
    public static void UnitBonusSources(Frame fr, BaseState baseState, EntityType type,
        System.Collections.Generic.List<(BuildingConfig building, BuildingBonus bonus)> result) {
        result.Clear();
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var config = buildings[i];
            var applies = config.kind == BuildingKind.Bonus ||
                          (config.kind == BuildingKind.Units && config.unitType == type);
            if (!applies || !IsActive(fr, baseState, config)) continue;
            var bonus = TotalBonus(config, StateOf(baseState, config));
            if (!bonus.IsEmpty) result.Add((config, bonus));
        }
    }

    /** Бонус турелям: мастерская башен + бонусные здания. */
    public static BuildingBonus TurretBonus(Frame fr, BaseState baseState) {
        return Sum(fr, baseState, BuildingKind.Towers);
    }

    /** Доход ресурса за фазу от экономических и бонусных зданий с этим ресурсом. */
    public static int IncomeBonus(Frame fr, BaseState baseState, ResourceType resource) {
        var income = 0;
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var config = buildings[i];
            if (config.kind != BuildingKind.Economy && config.kind != BuildingKind.Bonus) continue;
            if (config.resource != resource || !IsActive(fr, baseState, config)) continue;
            income += TotalBonus(config, StateOf(baseState, config)).income;
        }

        return income;
    }

    private static BuildingBonus Sum(Frame fr, BaseState baseState, BuildingKind kind) {
        var bonus = default(BuildingBonus);
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var config = buildings[i];
            if (config.kind != kind && config.kind != BuildingKind.Bonus) continue;
            if (!IsActive(fr, baseState, config)) continue;
            bonus += TotalBonus(config, StateOf(baseState, config));
        }

        return bonus;
    }

    /**
     * Смена эпохи: выбранные специализации сбрасываются (здание остаётся на последнем тире),
     * игрок выбирает заново из специализаций новой эпохи.
     */
    public static void ResetSpecializations(Frame fr, BaseState baseState) {
        var changed = false;
        foreach (var pair in baseState.Buildings) {
            if (!pair.Value.IsSpecialized) continue;
            pair.Value.Specialization = -1;
            changed = true;
        }

        if (!changed) return;
        baseState.BuildingsVersion++;
        RefreshTeam(fr, baseState.Team);
    }

    // ---------- Применение ----------

    /** Статы, здоровье и способности от зданий. Вызывается после полного сброса юнита. */
    public static void ApplyToUnit(Frame fr, UnitState unit, UnitConfig config) {
        if (!fr.TryFindBaseByTeam(unit.Team, out var baseState)) return;
        var bonus = UnitBonus(fr, baseState, config.entityType);
        if (bonus.IsEmpty) return;

        AddModifier(unit, StatType.Damage, bonus.unitDamage);
        AddModifier(unit, StatType.AttackSpeed, bonus.unitAttackSpeed);
        AddModifier(unit, StatType.MoveSpeed, bonus.unitMoveSpeed);
        if (bonus.unitCritChance != 0f) {
            unit.Stats.AddModifier(new StatModifier(StatType.CritChance, StatModifierMode.Flat, bonus.unitCritChance,
                StatModifierSource.Building));
        }

        if (bonus.unitHealth != 0f) {
            var maxHealth = Mathf.Max(1, Mathf.RoundToInt(config.maxHealth * (1f + bonus.unitHealth)));
            unit.MaxHealth = maxHealth;
            unit.Health = maxHealth;
        }

        GrantAbilities(fr, unit, config, bonus.unitAbilities);
    }

    /** Повторная выдача способностей после их переинициализации (начало боя). */
    public static void ApplyAbilities(Frame fr, UnitState unit, UnitConfig config) {
        if (!fr.TryFindBaseByTeam(unit.Team, out var baseState)) return;
        GrantAbilities(fr, unit, config, UnitBonus(fr, baseState, config.entityType).unitAbilities);
    }

    private static void GrantAbilities(Frame fr, UnitState unit, UnitConfig config, UnitAbility abilities) {
        if (abilities == UnitAbility.None) return;
        for (var bit = 1; bit != 0 && bit <= (int)abilities; bit <<= 1) {
            var ability = (UnitAbility)bit;
            if ((abilities & ability) != 0) unit.Abilities.Grant(ability, config, fr.Tick);
        }
    }

    private static void AddModifier(UnitState unit, StatType stat, float value) {
        if (value == 0f) return;
        unit.Stats.AddModifier(new StatModifier(stat, StatModifierMode.AdditivePercent, value,
            StatModifierSource.Building));
    }

    public static void ApplyToTurret(Frame fr, TurretState turret) {
        if (!fr.TryFindBaseByTeam(turret.Team, out var baseState)) return;
        var bonus = TurretBonus(fr, baseState);
        turret.DamageMultiplier = Mathf.Max(0f, 1f + bonus.turretDamage);
        turret.RangeMultiplier = Mathf.Max(0f, 1f + bonus.turretRange);
        turret.AttackSpeedMultiplier = Mathf.Max(0.05f, 1f + bonus.turretAttackSpeed);
    }

    /**
     * Пересчёт бонусов после постройки/улучшения (фаза закупки): юниты команды стоят
     * на своих клетках, поэтому их можно полностью сбросить; турели получают новые множители.
     */
    public static void RefreshTeam(Frame fr, Team team) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.Team != team) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;
            // Пересчёт бонусов не лечит раненых
            UnitDeployUtility.Refresh(fr, unit, config, true);
        }

        foreach (var pair in fr.Turrets) {
            if (pair.Value.Team == team) ApplyToTurret(fr, pair.Value);
        }
    }
}
