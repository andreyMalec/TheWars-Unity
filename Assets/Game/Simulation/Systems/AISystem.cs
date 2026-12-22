using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Минимальный ИИ (детерминированный, без случайностей). В фазе закупки раз в несколько тиков
/// принимает одно решение по приоритету:
///   1. выставляет юнитов из руки по ролям: ближний бой — вперёд, стрелки и саппорты — назад, к центру;
///   2. строит добычу еды, если её нет;
///   3. держит безопасный минимум армии (не меньше MinArmyUnits и SafeArmyShare от армии противника);
///   4. ЭКОНОМИКА В ПРИОРИТЕТЕ: из построек и улучшений добывающих зданий выбирает самую выгодную
///      (цена / прирост дохода; ресурс, которого ещё нет, ценнее). Не хватает — копит, пропуская покупки,
///      если накопить можно за MaxSaveRounds раундов;
///   5. армия до размера армии противника с запасом, соблюдая пропорции ролей:
///      под нужного юнита строит казарму и добычу недостающего ресурса, а если не хватает — копит;
///   6. переход в новую эпоху, остальные казармы, улучшения казарм, остаток — в армию.
/// Турели и мастерскую башен не строит. У своих казарм включает докупку погибших.
/// </summary>
public sealed class AISystem : ISystem {
    public const Team AiTeam = Team.Right;
    // Сколько тиков ждать между решениями (команды применяются на следующем тике)
    private const int ActionIntervalTicks = 2;
    // Армия ИИ должна быть больше армии игрока хотя бы на эту долю
    private const float ArmyAdvantage = 1.2f;
    // Минимальная армия в первом раунде
    private const int MinArmyUnits = 3;
    // Ниже этой доли армии противника армия важнее экономики
    private const float SafeArmyShare = 0.8f;
    // На сколько раундов дохода вперёд ИИ готов копить на экономическое здание
    private const int MaxSaveRounds = 2;
    // Ресурсы эпох дефицитнее еды: при сравнении цен и дохода считаются дороже
    private const int EpochResourceWeight = 3;

    // Желаемые доли ролей: пехота, стрелки, тяжёлые, специалисты
    private static readonly float[] RoleShare = { 0.4f, 0.3f, 0.15f, 0.15f };

    private int _nextActionTick;
    // Отложено на экономическое здание: остальные траты — только сверх резерва
    private Price _reserve;

    // Последнее решение и резерв (для отладки: дебаг-меню, тесты)
    public static string LastDecision { get; private set; } = "";
    public static string LastReserve { get; private set; } = "";
    private readonly List<GridCoord> _cells = new();
    private readonly HashSet<GridCoord> _reserved = new();

    public void Init(Simulation simulation) {
    }

    public void Run(Simulation s, Frame fr) {
        if (!s.AiAutoPlay) return;
        if (!fr.IsBuyPhase) return;
        if (fr.Tick < _nextActionTick) return;
        if (!fr.TryFindBaseByTeam(AiTeam, out var baseState)) return;

        if (Decide(s, fr, baseState)) {
            _nextActionTick = fr.Tick + ActionIntervalTicks;
        }

        LastReserve = _reserve.IsFree ? "" : _reserve.Describe();
    }

    private bool Decide(Simulation s, Frame fr, BaseState baseState) {
        _reserve = new Price(0);
        if (PlaceHand(s, fr, baseState)) return Note("расставляет руку");
        if (!HasActiveSource(fr, baseState, ResourceType.Food)) {
            // Без еды ничего не будет: копим на добычу
            return Note(TryBuildSource(s, fr, baseState, ResourceType.Food) ? "строит добычу еды" : "копит на добычу еды");
        }

        // Безопасный минимум армии важнее экономики
        var safe = WorkOnArmy(s, fr, baseState, SafeArmyTarget(fr));
        if (IsDone(safe)) return Note(safe == Step.Done ? "армия: безопасный минимум" : "копит на безопасный минимум армии");

        // Переход в эпоху бесплатный (по накопленной еде)
        if (UpgradeEpoch(s, fr, baseState)) return Note("новая эпоха");

        // Экономика в приоритете: строим самое выгодное улучшение добычи,
        // а если не хватает — резервируем его цену (тратим только сверх неё)
        if (InvestInEconomy(s, fr, baseState) == Step.Done) return true;
        var saving = _reserve.IsFree ? "" : $" (копит на {_reserveTarget})";

        var army = WorkOnArmy(s, fr, baseState, ArmyTarget(fr));
        if (IsDone(army)) return Note((army == Step.Done ? "армия до цели" : "копит на армию") + saving);
        if (BuildEconomy(s, fr, baseState)) return Note("стройка: добыча/казармы" + saving);
        if (UpgradeCheapest(s, fr, baseState, BuildingKind.Units)) return Note("улучшение казармы" + saving);
        if (WorkOnArmy(s, fr, baseState, int.MaxValue) == Step.Done) return Note("армия сверх цели" + saving);

        LastDecision = "ждёт" + saving;
        return false;
    }

    private static bool Note(string decision) {
        LastDecision = decision;
        return true;
    }

    /** Хватает ли с учётом резерва на экономическое здание. */
    private bool Affordable(BaseState baseState, in Price price) {
        for (var r = 0; r < ResourceBank.Count; r++) {
            var type = (ResourceType)r;
            var need = price.Amount(type);
            if (need <= 0) continue;
            // Свободно сверх резерва (не меньше нуля: недобранный резерв не блокирует другие ресурсы)
            var free = Mathf.Max(0, baseState.Bank[type] - _reserve.Amount(type));
            if (free < need) return false;
        }

        return true;
    }

    private static bool IsDone(Step step) => step == Step.Done || step == Step.Wait;

    private string _reserveTarget = "";

    private enum Step {
        // Команда отдана
        Done,
        // Копим ресурсы на нужное: остальное в этот раз не трогаем
        Wait,
        // Делать нечего (цель достигнута или некуда ставить)
        Skip,
    }

    // ---------- 1. Расстановка ----------

    private bool PlaceHand(Simulation s, Frame fr, BaseState baseState) {
        if (baseState.Hand.IsEmpty) return false;

        _reserved.Clear();
        var placed = false;
        var entries = baseState.Hand.Entries;
        for (var i = 0; i < entries.Count; i++) {
            var config = fr.FindConfig<UnitConfig>(entries[i].UnitConfigId);
            if (config == null) continue;
            for (var n = 0; n < entries[i].Count; n++) {
                if (!TryPickCell(fr, config, out var cell)) return placed;
                _reserved.Add(cell);
                s.EnqueueCommand(new SpawnUnitCommand(AiTeam, config.id, cell));
                placed = true;
            }
        }

        return placed;
    }

    /** Передний край — для пехоты и тяжёлых, задний — для стрелков и саппортов; колонки от центра к краям. */
    private bool TryPickCell(Frame fr, UnitConfig config, out GridCoord cell) {
        var front = IsFrontLine(config);
        var grid = fr.Grid;
        var center = (grid.Columns - 1) * 0.5f;

        _cells.Clear();
        foreach (var candidate in grid.GetTeamHalfCells(AiTeam)) _cells.Add(candidate);
        _cells.Sort((a, b) => {
            // Ряд: от линии фронта (для передних) или от базы (для задних)
            var byRow = DistanceToFront(grid, a.Row).CompareTo(DistanceToFront(grid, b.Row));
            if (byRow != 0) return front ? byRow : -byRow;
            // Колонка: ближе к центру, при равенстве — меньший номер
            var byCenter = Mathf.Abs(a.Column - center).CompareTo(Mathf.Abs(b.Column - center));
            return byCenter != 0 ? byCenter : a.Column.CompareTo(b.Column);
        });

        for (var i = 0; i < _cells.Count; i++) {
            var candidate = _cells[i];
            if (_reserved.Contains(candidate)) continue;
            if (!UnitDeployUtility.CanDeploy(fr, AiTeam, candidate)) continue;
            cell = candidate;
            return true;
        }

        cell = default;
        return false;
    }

    /** 0 — ряд у середины поля, больше — ближе к своей базе. */
    public static int DistanceToFront(IsometricGrid grid, int row) {
        var split = grid.Rows - grid.LeftHalfRows;
        return AiTeam == Team.Right ? split - 1 - row : row - split;
    }

    private static bool IsFrontLine(UnitConfig config) {
        // Стрелки и специалисты (Type2, Type4) — сзади, если они бьют издалека
        if (config.attackType == UnitAttackType.Ranged) return false;
        return true;
    }

    // ---------- 2. Эпоха ----------

    private static bool UpgradeEpoch(Simulation s, Frame fr, BaseState baseState) {
        var config = fr.FindConfig<BaseConfig>(baseState.ConfigId);
        if (config == null || baseState.ResourcesCollected < config.upgradeCost) return false;

        var epochs = fr.Epoches();
        var next = epochs.IndexOf(baseState.Epoch) + 1;
        if (next <= 0 || next >= epochs.Length) return false;
        if (fr.FindConfig<BaseConfig>(epochs[next], EntityType.Type1) == null) return false;

        s.EnqueueCommand(new UpgradeBaseCommand(AiTeam));
        return true;
    }

    // ---------- 3. Экономика ----------

    /** Экономика сверх необходимого: вторая добыча еды, добыча ресурсов эпохи, остальные казармы. */
    private bool BuildEconomy(Simulation s, Frame fr, BaseState baseState) {
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            if (building.kind == BuildingKind.Economy && building.resource == ResourceType.Food &&
                TryBuild(s, fr, baseState, building)) {
                return true;
            }
        }

        // Добыча ресурсов открытых эпох, от старых к новым: ресурс прошлой эпохи нужен для построек новой
        var epochIndex = BuildingUtility.EpochIndex(fr, baseState.Epoch);
        for (var e = 0; e <= epochIndex; e++) {
            var resource = ResourceUtility.ForEpoch(e);
            if (resource == ResourceType.Food || HasActiveSource(fr, baseState, resource)) continue;
            // Не хватает на добычу — копим на неё, а не тратим на казармы
            return TryBuildSource(s, fr, baseState, resource) || CanEverBuildSource(fr, baseState, resource);
        }

        for (var t = 0; t < 4; t++) {
            if (TryBuild(s, fr, baseState, fr.Layout.FindUnitBuilding((EntityType)t))) return true;
        }

        return false;
    }

    private static bool HasActiveSource(Frame fr, BaseState baseState, ResourceType resource) {
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            if (building.kind == BuildingKind.Economy && building.resource == resource &&
                BuildingUtility.IsActive(fr, baseState, building)) {
                return true;
            }
        }

        return false;
    }

    private bool TryBuildSource(Simulation s, Frame fr, BaseState baseState, ResourceType resource) {
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            if (building.kind != BuildingKind.Economy || building.resource != resource) continue;
            if (TryBuild(s, fr, baseState, building)) return true;
        }

        return false;
    }

    /** Постройка (T0), если здание видно, не построено и хватает ресурсов. */
    private bool TryBuild(Simulation s, Frame fr, BaseState baseState, BuildingConfig building) {
        if (building == null || building.tiers == null || building.tiers.Length == 0) return false;
        if (!BuildingUtility.IsVisible(fr, baseState, building)) return false;
        if (BuildingUtility.StateOf(baseState, building).IsBuilt) return false;
        if (!Affordable(baseState, ResourceUtility.PriceOf(building.tiers[0]))) return false;

        s.EnqueueCommand(new UpgradeBuildingCommand(AiTeam, building.id));
        if (building.kind == BuildingKind.Units) {
            s.EnqueueCommand(new SetAutoRebuyCommand(AiTeam, building.id, true));
        }

        return true;
    }

    // ---------- 4. Армия ----------

    /** Целевая "стоимость" армии: армия противника с запасом, но не меньше минимума. */
    private static int ArmyTarget(Frame fr) {
        var enemy = 0;
        var cheapest = int.MaxValue;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.IsSummoned) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;
            if (unit.Team != AiTeam) enemy += Value(config);
            cheapest = Mathf.Min(cheapest, Value(config));
        }

        var minimum = MinArmyUnits * (cheapest == int.MaxValue ? 10 : cheapest);
        return Mathf.Max(minimum, Mathf.CeilToInt(enemy * ArmyAdvantage));
    }

    /** Безопасный минимум: доля армии противника, но не меньше минимума. */
    private static int SafeArmyTarget(Frame fr) {
        var enemy = 0;
        var cheapest = int.MaxValue;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.IsSummoned) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;
            if (unit.Team != AiTeam) enemy += Value(config);
            cheapest = Mathf.Min(cheapest, Value(config));
        }

        var minimum = MinArmyUnits * (cheapest == int.MaxValue ? 10 : cheapest);
        return Mathf.Max(minimum, Mathf.CeilToInt(enemy * SafeArmyShare));
    }

    /** Условная ценность юнита: еда + ресурсы эпох (они дороже). */
    private static int Value(UnitConfig config) {
        var value = config.cost;
        if (config.extraCost != null) {
            foreach (var extra in config.extraCost) value += extra.amount * 3;
        }

        return Mathf.Max(1, value);
    }

    /**
     * Армия до цели. Роли перебираются по дефициту: первая, которую можно купить прямо сейчас,
     * покупается. Иначе работаем на самую нужную роль: строим её казарму / добычу ресурса
     * или копим на них и на самого юнита.
     */
    private Step WorkOnArmy(Simulation s, Frame fr, BaseState baseState, int targetValue) {
        var own = 0;
        var counts = new int[4];
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive || unit.Team != AiTeam || unit.IsSummoned) continue;
            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            if (config == null) continue;
            own += Value(config);
            var type = (int)config.entityType;
            if (type < counts.Length) counts[type]++;
        }

        own += HandValue(fr, baseState);
        if (own >= targetValue) return Step.Skip;
        if (!HasFreeCell(fr)) return Step.Skip;

        // Роли по убыванию дефицита (детерминированно: при равенстве — меньший тип)
        var total = counts[0] + counts[1] + counts[2] + counts[3] + 1;
        var roles = new List<int>();
        for (var t = 0; t < 4; t++) {
            if (fr.FindConfig<UnitConfig>(baseState.Epoch, (EntityType)t) != null) roles.Add(t);
        }

        if (roles.Count == 0) return Step.Skip;
        roles.Sort((a, b) => {
            var byDeficit = (RoleShare[b] * total - counts[b]).CompareTo(RoleShare[a] * total - counts[a]);
            return byDeficit != 0 ? byDeficit : a.CompareTo(b);
        });

        // Казарма нанимает юнита прошлой эпохи — сперва прокачиваем её до нового юнита
        foreach (var t in roles) {
            var barracks = fr.Layout.FindUnitBuilding((EntityType)t);
            if (barracks == null || !BuildingUtility.IsActive(fr, baseState, barracks)) continue;
            var epochUnit = fr.FindConfig<UnitConfig>(baseState.Epoch, (EntityType)t);
            if (BuildingUtility.HiredUnit(fr, baseState, barracks) == epochUnit) continue;
            if (TryUpgrade(s, fr, baseState, barracks)) return Step.Done;
        }

        // Можно купить прямо сейчас?
        foreach (var t in roles) {
            var unit = HireableUnit(fr, baseState, (EntityType)t);
            if (!BuildingUtility.CanHire(fr, baseState, unit)) continue;
            if (!Affordable(baseState, ResourceUtility.PriceOf(unit))) continue;
            s.EnqueueCommand(new BuyUnitCommand(AiTeam, unit));
            return Step.Done;
        }

        // Работаем на самую нужную роль, которую в принципе можно получить
        foreach (var t in roles) {
            var unit = fr.FindConfig<UnitConfig>(baseState.Epoch, (EntityType)t);
            var barracks = fr.Layout.FindUnitBuilding((EntityType)t);
            if (barracks != null && !BuildingUtility.IsVisible(fr, baseState, barracks)) continue;

            if (!BuildingUtility.CanHire(fr, baseState, unit)) {
                // Построена, но не прокачана до юнита эпохи: копим на тир (покупку старого юнита уже пробовали)
                if (barracks != null && BuildingUtility.StateOf(baseState, barracks).IsBuilt) {
                    if (TryUpgrade(s, fr, baseState, barracks)) return Step.Done;
                    continue;
                }

                return TryBuild(s, fr, baseState, barracks) ? Step.Done : Step.Wait;
            }

            // Не хватает ресурса эпохи и нет его добычи — строим её (или копим на неё)
            if (unit.extraCost != null) {
                foreach (var extra in unit.extraCost) {
                    if (extra.amount <= 0 || baseState.Bank[extra.type] >= extra.amount) continue;
                    if (HasActiveSource(fr, baseState, extra.type)) continue;
                    if (!CanEverBuildSource(fr, baseState, extra.type)) goto nextRole;
                    return TryBuildSource(s, fr, baseState, extra.type) ? Step.Done : Step.Wait;
                }
            }

            // Всё есть, просто не хватает на самого юнита — копим
            return Step.Wait;
            nextRole: ;
        }

        return Step.Skip;
    }

    // ---------- Экономика в приоритете ----------

    /**
     * Самое выгодное вложение в добычу: постройка или следующий тир экономического здания
     * с наименьшим "сроком окупаемости" (цена / прирост дохода). Здание ресурса, которого ещё
     * не добываем, ценится вдвое выше. Если не хватает, но накопить можно за MaxSaveRounds раундов —
     * копим (Wait), пропуская покупки.
     */
    private Step InvestInEconomy(Simulation s, Frame fr, BaseState baseState) {
        BuildingConfig best = null;
        var bestPayback = float.MaxValue;
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            if (building.kind != BuildingKind.Economy || building.tiers == null) continue;
            if (!BuildingUtility.IsVisible(fr, baseState, building)) continue;

            var next = BuildingUtility.StateOf(baseState, building).Tier + 1;
            if (next >= building.tiers.Length) continue;
            var tier = building.tiers[next];
            if (!BuildingUtility.IsEpochReached(fr, baseState, tier.requiredEpoch)) continue;

            var price = ResourceUtility.PriceOf(tier);
            if (!CanSaveFor(fr, baseState, price)) continue;

            var gain = tier.bonus.income * (building.resource == ResourceType.Food ? 1 : EpochResourceWeight);
            if (next == 0 && building.resource != ResourceType.Food &&
                !HasActiveSource(fr, baseState, building.resource)) {
                gain *= 2;
            }

            if (gain <= 0) continue;
            var payback = PriceValue(price) / (float)gain;
            if (payback < bestPayback) {
                bestPayback = payback;
                best = building;
            }
        }

        if (best == null) return Step.Skip;

        var bestTier = best.tiers[BuildingUtility.StateOf(baseState, best).Tier + 1];
        var bestPrice = ResourceUtility.PriceOf(bestTier);
        if (!baseState.Bank.CanAfford(bestPrice)) {
            _reserve = bestPrice;
            _reserveTarget = $"{best.name} T{BuildingUtility.StateOf(baseState, best).Tier + 1}";
            return Step.Wait;
        }

        LastDecision = $"экономика: {best.name} T{BuildingUtility.StateOf(baseState, best).Tier + 1}";
        s.EnqueueCommand(new UpgradeBuildingCommand(AiTeam, best.id));
        return Step.Done;
    }

    private static int PriceValue(in Price price) {
        var value = price.Food;
        foreach (var extra in price.Extra) value += extra.amount * EpochResourceWeight;
        return Mathf.Max(1, value);
    }

    /** Хватает сейчас или хватит за MaxSaveRounds раундов текущего дохода. */
    private static bool CanSaveFor(Frame fr, BaseState baseState, in Price price) {
        for (var r = 0; r < ResourceBank.Count; r++) {
            var type = (ResourceType)r;
            var missing = price.Amount(type) - baseState.Bank[type];
            if (missing <= 0) continue;

            var income = IncomePerRound(fr, baseState, type);
            if (income <= 0 || missing > income * MaxSaveRounds) return false;
        }

        return true;
    }

    private static int IncomePerRound(Frame fr, BaseState baseState, ResourceType type) {
        var income = BuildingUtility.IncomeBonus(fr, baseState, type);
        if (type == ResourceType.Food) {
            var config = fr.FindConfig<BaseConfig>(baseState.ConfigId);
            if (config != null) income += config.incomePerPhase;
        }

        return income;
    }

    private static int HandValue(Frame fr, BaseState baseState) {
        var value = 0;
        var entries = baseState.Hand.Entries;
        for (var i = 0; i < entries.Count; i++) {
            var config = fr.FindConfig<UnitConfig>(entries[i].UnitConfigId);
            if (config != null) value += Value(config) * entries[i].Count;
        }

        return value;
    }

    private static bool CanEverBuildSource(Frame fr, BaseState baseState, ResourceType resource) {
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            if (building.kind == BuildingKind.Economy && building.resource == resource &&
                BuildingUtility.IsVisible(fr, baseState, building)) {
                return true;
            }
        }

        return false;
    }

    private static bool HasFreeCell(Frame fr) {
        foreach (var cell in fr.Grid.GetTeamHalfCells(AiTeam)) {
            if (UnitDeployUtility.CanDeploy(fr, AiTeam, cell)) return true;
        }

        return false;
    }

    // ---------- 5. Улучшения ----------

    /** Юнит, которого казарма типа нанимает сейчас (без казармы — юнит эпохи базы). */
    private static UnitConfig HireableUnit(Frame fr, BaseState baseState, EntityType type) {
        var barracks = fr.Layout.FindUnitBuilding(type);
        return barracks != null
            ? BuildingUtility.HiredUnit(fr, baseState, barracks)
            : fr.FindConfig<UnitConfig>(baseState.Epoch, type);
    }

    /** Следующий тир здания, если он доступен по эпохе и по карману. */
    private bool TryUpgrade(Simulation s, Frame fr, BaseState baseState, BuildingConfig building) {
        if (!BuildingUtility.IsActive(fr, baseState, building) || building.tiers == null) return false;
        var next = BuildingUtility.StateOf(baseState, building).Tier + 1;
        if (next >= building.tiers.Length) return false;
        var tier = building.tiers[next];
        if (!BuildingUtility.IsEpochReached(fr, baseState, tier.requiredEpoch)) return false;
        if (!Affordable(baseState, ResourceUtility.PriceOf(tier))) return false;
        s.EnqueueCommand(new UpgradeBuildingCommand(AiTeam, building.id));
        return true;
    }

    private bool UpgradeCheapest(Simulation s, Frame fr, BaseState baseState, BuildingKind kind) {
        BuildingConfig best = null;
        var bestCost = int.MaxValue;
        var buildings = fr.Layout.Buildings;
        for (var i = 0; i < buildings.Count; i++) {
            var building = buildings[i];
            if (building.kind != kind || !BuildingUtility.IsActive(fr, baseState, building)) continue;

            var state = BuildingUtility.StateOf(baseState, building);
            var next = state.Tier + 1;
            if (next >= building.tiers.Length) continue;
            var tier = building.tiers[next];
            if (!BuildingUtility.IsEpochReached(fr, baseState, tier.requiredEpoch)) continue;

            var price = ResourceUtility.PriceOf(tier);
            if (!Affordable(baseState, price)) continue;
            if (tier.cost < bestCost) {
                bestCost = tier.cost;
                best = building;
            }
        }

        if (best == null) return false;
        s.EnqueueCommand(new UpgradeBuildingCommand(AiTeam, best.id));
        return true;
    }
}
