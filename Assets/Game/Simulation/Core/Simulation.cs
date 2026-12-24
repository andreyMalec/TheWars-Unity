using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

public sealed class Simulation {
    public const int TickRate = 60;

    private readonly List<ISystem> _systems = new();
    public IReadOnlyList<ISystem> Systems => _systems;
    // Маркеры профайлера по системам (видны в Unity Profiler как "Sim.<Система>")
    private readonly List<ProfilerMarker> _markers = new();

    // Замер времени систем (дебаг/тесты): накопленные тики Stopwatch по индексу системы
    public bool CollectTimings { get; set; }
    public readonly Dictionary<string, double> SystemMilliseconds = new();
    private readonly System.Diagnostics.Stopwatch _stopwatch = new();
    private readonly CommandQueue _commandQueue = new();

    public World World { get; }
    public IsometricGrid Grid => Frame.Grid;
    public Frame Frame { get; }
    public EventBus Events { get; }
    // Автоматические действия ИИ (AISystem); отключается из дебаг-меню для ручного управления
    public bool AiAutoPlay { get; set; } = true;
    // ИИ играет и за вторую команду (симуляция ИИ против ИИ)
    public bool AiPlaysBothTeams { get; set; }
    public readonly Queue<BuyUnitRequest> BuyUnitRequests = new();
    public readonly Queue<SpawnUnitRequest> SpawnRequests = new();
    public readonly Queue<MoveUnitRequest> MoveUnitRequests = new();
    public readonly Queue<MoveGroupRequest> MoveGroupRequests = new();
    public readonly Queue<ReturnUnitRequest> ReturnUnitRequests = new();
    public readonly Queue<BuildTurretRequest> BuildTurretRequests = new();
    public readonly Queue<DestroyTurretRequest> DestroyTurretRequests = new();
    public readonly Queue<BuySlotRequest> BuySlotRequests = new();
    public readonly Queue<BuildingRequest> BuildingRequests = new();
    public readonly Queue<UpgradeBaseRequest> UpgradeRequests = new();
    public readonly Queue<SpecialWeaponRequest> SpecialWeaponRequests = new();
    public readonly Queue<StartBattleRequest> StartBattleRequests = new();
    public readonly Queue<DamageRequest> DamageRequests = new();
    public readonly Queue<StatusRequest> StatusRequests = new();
    public readonly Queue<SpellSpawnRequest> SpellSpawnRequests = new();
    public readonly Queue<CorpseSpawnRequest> CorpseSpawnRequests = new();
    public readonly Queue<int> ProjectileRemovalRequests = new();

    // Счётчики попаданий для статусов с hitsToProc
    public readonly StatusHitTracker StatusHits = new();

    public Simulation(ConfigDatabase configDatabase, int tickRate) {
        Frame = new Frame(1f / tickRate, configDatabase);
        SimLog.Frame = Frame;
        Events = new EventBus();
        var w = configDatabase.World;
        w.groundObject = GameObject.FindGameObjectWithTag("Ground");
        World = w;

        _systems.Add(new PhaseSystem());
        _systems.Add(new EconomySystem());
        _systems.Add(new BuildingSystem());
        _systems.Add(new BuildTurretSystem());
        _systems.Add(new DestroyTurretSystem());
        _systems.Add(new SpawnSystem());
        _systems.Add(new BaseUpgradeSystem());
        _systems.Add(new BuySlotSystem());
        _systems.Add(new MovementSystem());
        _systems.Add(new TargetSystem());
        _systems.Add(new UnitAbilitySystem());
        _systems.Add(new UnitWeaponSystem());
        _systems.Add(new TurretWeaponSystem());
        _systems.Add(new ProjectileSystem());
        _systems.Add(new SpellSystem());
        _systems.Add(new AbilitySystem());
        _systems.Add(new DamageSystem());
        _systems.Add(new StatusSystem());
        _systems.Add(new DeathSystem());
        _systems.Add(new CorpseSystem());
        _systems.Add(new AISystem(AISystem.AiTeam));
        // Второй ИИ (ИИ против ИИ): работает, только если включён AiPlaysBothTeams
        _systems.Add(new AISystem(AISystem.AiTeam == Team.Left ? Team.Right : Team.Left));

        for (var i = 0; i < _systems.Count; i++) {
            _systems[i].Init(this);
            _markers.Add(new ProfilerMarker("Sim." + _systems[i].GetType().Name));
        }
    }

    public void EnqueueCommand(ICommand command) {
        _commandQueue.Enqueue(command);
    }

    public void Tick() {
        SimLog.Frame = Frame;
        _commandQueue.ExecuteAll(this);

        for (var i = 0; i < _systems.Count; i++) {
            if (CollectTimings) _stopwatch.Restart();
            _markers[i].Begin();
            try {
                _systems[i].Run(this, Frame);
            } catch (Exception e) {
                Debug.LogError(e);
            } finally {
                _markers[i].End();
            }

            if (CollectTimings) {
                var name = _systems[i].GetType().Name;
                SystemMilliseconds.TryGetValue(name, out var total);
                SystemMilliseconds[name] = total + _stopwatch.Elapsed.TotalMilliseconds;
            }
        }

        Frame.Tick++;
    }
}