using System.Collections.Generic;
using System.Collections.Immutable;
using UnityEngine;

public sealed class Frame {
    private readonly EntityIdGenerator _entityIdGenerator = new EntityIdGenerator();

    public IReadOnlyDictionary<int, BaseState> Bases => _bases;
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

    public int Tick = 0;
    public float DeltaTime { get; private set; }

    public Frame(float tickDeltaTime, ConfigDatabase configDatabase) {
        DeltaTime = tickDeltaTime;
        _configDatabase = configDatabase;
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

    public bool TryGetEntityPositionAndTeam(int entityId, out Vector2 position, out Team team) {
        if (TryGetEntityPosition(entityId, out position)) {
            return TryGetEntityTeam(entityId, out team);
        }

        team = 0;
        return false;
    }

    public bool TryGetEntityPosition(int entityId, out Vector2 position) {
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

        position = Vector2.zero;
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

    public bool GetEntityWorldBounds(int entityId, out Vector2 min, out Vector2 max) {
        if (Units.TryGetValue(entityId, out var unit)) {
            var config = FindConfig<UnitConfig>(unit.ConfigId);
            UnitColliderUtility.GetWorldColliderBox(
                config.colliderBox,
                unit.Position,
                UnitColliderUtility.IsMirrored(unit.Direction),
                out min,
                out max);
            return true;
        }

        if (Bases.TryGetValue(entityId, out var baseState)) {
            var config = FindConfig<BaseConfig>(baseState.ConfigId);
            BaseBoundsUtility.GetWorldBounds(baseState, config, out min, out max);
            return true;
        }

        if (Corpses.TryGetValue(entityId, out var corpse)) {
            var config = FindConfig<CorpseConfig>(corpse.ConfigId);
            var radius = config != null ? config.RadiusFor(corpse.Tier) : 1f;
            var extent = new Vector2(radius, radius);
            min = corpse.Position - extent;
            max = corpse.Position + extent;
            return true;
        }

        min = Vector2.zero;
        max = Vector2.zero;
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

    public Vector2 GetEnemyBasePosition(int entityId) {
        if (Units.TryGetValue(entityId, out var unit)) {
            return GetEnemyBasePosition(unit);
        }

        return Vector2.zero;
    }

    public Vector2 GetEnemyBasePosition(UnitState unit) {
        // Очарованный юнит считается частью вражеской команды
        var team = unit.CharmedByStatus ? unit.CharmOriginalTeam : unit.Team;
        foreach (var pair in _bases) {
            if (pair.Value.Team != team) {
                return pair.Value.Position;
            }
        }

        return Vector2.zero;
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