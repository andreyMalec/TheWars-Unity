using System.Collections.Generic;
using System.Collections.Immutable;
using UnityEngine;

public sealed class Frame {
    private readonly EntityIdGenerator _entityIdGenerator = new EntityIdGenerator();

    public IReadOnlyDictionary<int, BaseState> Bases => _bases;
    // Статистика боёв по типам юнитов (только счётчики, на симуляцию не влияет)
    public BattleStats Stats { get; } = new();
    public IReadOnlyDictionary<int, UnitState> Units => _units;
    public IReadOnlyDictionary<int, TurretState> Turrets => _turrets;
    public IReadOnlyDictionary<int, ProjectileState> Projectiles => _projectiles;
    public IReadOnlyDictionary<int, SpellState> Spells => _spells;
    public IReadOnlyDictionary<int, CorpseState> Corpses => _corpses;

    private readonly Dictionary<int, BaseState> _bases = new();
    private readonly Dictionary<int, UnitState> _units = new();
    private readonly Dictionary<int, TurretState> _turrets = new();
    private readonly Dictionary<int, ProjectileState> _projectiles = new();
    private readonly Dictionary<int, SpellState> _spells = new();
    private readonly Dictionary<int, CorpseState> _corpses = new();

    private readonly ConfigDatabase _configDatabase;

    public IsometricGrid Grid { get; }
    // Здания на базе: сетка и конфиги
    public BaseLayout Layout { get; }
    public int Tick = 0;
    public float DeltaTime { get; private set; }

    public GamePhase Phase { get; private set; } = GamePhase.Buy;
    // Номер раунда (закупка + бой), с 1; увеличивается по окончании боя
    public int Round { get; private set; } = 1;

    public void NextRound() {
        Round++;
    }
    public int PhaseTicksRemaining { get; private set; }
    public int PhaseTotalTicks { get; private set; }

    public bool IsBuyPhase => Phase == GamePhase.Buy;
    public bool IsBattlePhase => Phase == GamePhase.Battle;
    public float PhaseSecondsRemaining => PhaseTicksRemaining / (float)Simulation.TickRate;
    // false — фаза без ограничения по времени (закупка)
    public bool IsPhaseTimed { get; private set; }

    /** durationTicks <= 0 — фаза без таймера, заканчивается только по событию. */
    public void SetPhase(GamePhase phase, int durationTicks) {
        Phase = phase;
        IsPhaseTimed = durationTicks > 0;
        PhaseTicksRemaining = Mathf.Max(0, durationTicks);
        PhaseTotalTicks = PhaseTicksRemaining;
        SimLog.Log(LogCategory.Phase, $"Фаза {phase}, {durationTicks} тиков");
    }

    public bool AdvancePhaseTick() {
        if (!IsPhaseTimed) return false;
        if (PhaseTicksRemaining > 0) {
            PhaseTicksRemaining--;
        }
        return PhaseTicksRemaining <= 0;
    }

    public Frame(float tickDeltaTime, ConfigDatabase configDatabase) {
        DeltaTime = tickDeltaTime;
        _configDatabase = configDatabase;
        Grid = new IsometricGrid(configDatabase.World.grid);
        Layout = new BaseLayout(configDatabase.World.baseLayout, configDatabase.Epoches);
    }

    public ImmutableArray<Epoch> Epoches() {
        return _configDatabase.Epoches;
    }

    public T FindConfig<T>(ConfigId configId) where T : EntityConfig {
        return _configDatabase.GetConfig<T>(configId);
    }

    public T FindConfig<T>(Epoch epoch, EntityType type) where T : EntityConfig {
        return _configDatabase.GetConfig<T>(epoch, type);
    }

    public int GenerateEntityId() {
        return _entityIdGenerator.Next();
    }

    public void AddBase(BaseState state) {
        _bases[state.Id] = state;
    }

    public bool RemoveBase(int id) {
        return _bases.Remove(id);
    }

    public bool TryFindBase(int id, out BaseState state) {
        return _bases.TryGetValue(id, out state);
    }

    public bool TryFindBaseByTeam(Team team, out BaseState state) {
        foreach (var pair in _bases) {
            if (pair.Value.Team == team) {
                state = pair.Value;
                return true;
            }
        }

        state = null;
        return false;
    }

    public void AddUnit(UnitState state) {
        _units[state.Id] = state;
    }

    public bool RemoveUnit(int id) {
        return _units.Remove(id);
    }

    public bool TryFindUnit(int id, out UnitState state) {
        return _units.TryGetValue(id, out state);
    }

    public void AddTurret(TurretState state) {
        _turrets[state.Id] = state;
    }

    public bool RemoveTurret(int id) {
        return _turrets.Remove(id);
    }

    public bool TryFindTurret(int id, out TurretState state) {
        return _turrets.TryGetValue(id, out state);
    }

    public void AddProjectile(ProjectileState state) {
        _projectiles[state.Id] = state;
    }

    public bool RemoveProjectile(int id) {
        return _projectiles.Remove(id);
    }

    public bool TryFindProjectile(int id, out ProjectileState state) {
        return _projectiles.TryGetValue(id, out state);
    }

    public void AddSpell(SpellState state) {
        _spells[state.Id] = state;
    }

    public bool RemoveSpell(int id) {
        return _spells.Remove(id);
    }

    public bool TryFindSpell(int id, out SpellState state) {
        return _spells.TryGetValue(id, out state);
    }

    public void AddCorpse(CorpseState state) {
        _corpses[state.Id] = state;
    }

    public bool RemoveCorpse(int id) {
        return _corpses.Remove(id);
    }

    public bool TryFindCorpse(int id, out CorpseState state) {
        return _corpses.TryGetValue(id, out state);
    }

    public bool IsAlive(int entityId) {
        if (Units.TryGetValue(entityId, out var unit)) {
            return unit.IsAlive;
        }

        if (Bases.ContainsKey(entityId)) {
            return true;
        }

        if (Corpses.TryGetValue(entityId, out var corpse)) {
            return corpse.Health > 0;
        }

        return false;
    }

    public bool TryGetEntityPositionAndTeam(int entityId, out EntityPosition position, out Team team) {
        if (TryGetEntityPosition(entityId, out position)) {
            return TryGetEntityTeam(entityId, out team);
        }

        team = 0;
        return false;
    }

    public bool TryGetEntityPosition(int entityId, out EntityPosition position) {
        if (Units.TryGetValue(entityId, out var unit)) {
            position = unit.Position;
            return true;
        }

        if (Bases.TryGetValue(entityId, out var baseState)) {
            position = baseState.Position;
            return true;
        }

        if (Turrets.TryGetValue(entityId, out var turret)) {
            position = turret.Position;
            return true;
        }

        if (Projectiles.TryGetValue(entityId, out var projectile)) {
            position = projectile.Position;
            return true;
        }

        if (Spells.TryGetValue(entityId, out var spell)) {
            position = spell.Position;
            return true;
        }

        if (Corpses.TryGetValue(entityId, out var corpse)) {
            position = corpse.Position;
            return true;
        }

        position = EntityPosition.Zero;
        return false;
    }

    public bool TryGetEntityTeam(int entityId, out Team team) {
        if (Units.TryGetValue(entityId, out var unit)) {
            team = unit.Team;
            return true;
        }

        if (Bases.TryGetValue(entityId, out var baseState)) {
            team = baseState.Team;
            return true;
        }

        if (Turrets.TryGetValue(entityId, out var turret)) {
            team = turret.Team;
            return true;
        }

        if (Projectiles.TryGetValue(entityId, out var projectile)) {
            team = projectile.Team;
            return true;
        }

        if (Spells.TryGetValue(entityId, out var spell)) {
            team = spell.Team;
            return true;
        }

        if (Corpses.TryGetValue(entityId, out var corpse)) {
            team = corpse.Team;
            return true;
        }

        team = 0;
        return false;
    }

    public bool TryGetUnit(int entityId, out UnitState unit, out UnitConfig config) {
        if (Units.TryGetValue(entityId, out unit)) {
            config = FindConfig<UnitConfig>(unit.ConfigId);
            return true;
        }

        config = null;
        return false;
    }

    /** Радиус юнита/базы/кучи (круговая коллизия). */
    public float GetEntityRadius(int entityId) {
        if (Units.TryGetValue(entityId, out var unit)) {
            var config = FindConfig<UnitConfig>(unit.ConfigId);
            return config != null ? UnitColliderUtility.GetRadius(config) : 1f;
        }

        if (Bases.TryGetValue(entityId, out var baseState)) {
            var baseConfig = FindConfig<BaseConfig>(baseState.ConfigId);
            if (baseConfig == null) return 3f;
            var size = baseConfig.colliderSize;
            var halfExtents = 0.5f * new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
            return Mathf.Max(halfExtents.x, halfExtents.y);
        }

        if (Corpses.TryGetValue(entityId, out var corpse)) {
            var corpseConfig = FindConfig<CorpseConfig>(corpse.ConfigId);
            return corpseConfig != null ? corpseConfig.RadiusFor(corpse.Tier) : 1f;
        }

        return 0f;
    }

    /** Круговая проверка дальности в плоскости поля: расстояние между центрами минус радиус цели. */
    public bool IsInRange(EntityPosition origin, Damageable target, float range) {
        if (range <= 0f) return true;
        var radius = GetEntityRadius(target.Id);
        var reach = range + radius;
        return target.Position.FlatSqrDistanceTo(origin) <= reach * reach;
    }

    public EntityPosition GetEnemyBasePosition(int entityId) {
        if (Units.TryGetValue(entityId, out var unit)) {
            return GetEnemyBasePosition(unit);
        }

        return Vector2.zero;
    }

    public EntityPosition GetEnemyBasePosition(UnitState unit) {
        // Очарованный юнит считается частью вражеской команды
        var team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
        foreach (var pair in _bases) {
            if (pair.Value.Team != team) {
                return pair.Value.Position;
            }
        }

        return EntityPosition.Zero;
    }

    public BaseState GetEnemyBase(UnitState unit) {
        var team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
        foreach (var pair in _bases) {
            if (pair.Value.Team != team) {
                return pair.Value;
            }
        }

        return null;
    }

    public bool FindEnemyInDirection(Team team, Vector2 origin, Vector2 direction, out Damageable damageable) {
        return TargetingUtility.FindEnemyInDirection(this, team, origin, direction, out damageable);
    }

    public bool FindNearestEnemy(Team team, Vector2 origin, out Damageable damageable) {
        return TargetingUtility.FindNearestEnemy(this, team, origin, out damageable);
    }

    public int FindNearestEnemyId(Team team, Vector2 origin) {
        TargetingUtility.FindNearestEnemy(this, team, origin, out var damageable);
        return damageable?.Id ?? 0;
    }

    public Team LocalPlayerTeam() {
        return Team.Left;
    }
}