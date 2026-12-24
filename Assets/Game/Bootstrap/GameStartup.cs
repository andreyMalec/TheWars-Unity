using UnityEngine;

[DefaultExecutionOrder(-10000)]
public sealed class GameStartup : MonoBehaviour {
    [SerializeField] private GameObject playerUiPrefab;
    [SerializeField] private ConfigDatabase configDatabase;
    [Tooltip("Вариант запуска: Auto — из меню TheWars/Launch (в редакторе) или по типу сборки")]
    [SerializeField] private LaunchModeOverride launchMode = LaunchModeOverride.Auto;
    [SerializeField] private float cameraPadding = 4f;
    [Header("Camera angle")]
    [Tooltip("Наклон камеры к земле в градусах (90 — строго сверху)")]
    [Range(5f, 90f)] [SerializeField] private float cameraPitch = 30f;
    [Tooltip("Поворот камеры вокруг вертикали в градусах (45 — классическая изометрия)")]
    [SerializeField] private float cameraYaw = 45f;
    [Tooltip("Начальный orthographicSize; 0 — оставить как в камере")]
    [SerializeField] private float cameraOrthographicSize = 0f;

    public enum LaunchModeOverride {
        Auto,
        Production,
        Debug,
    }

    public static LaunchMode Mode { get; private set; } = LaunchMode.Debug;

    private void Awake() {
        Mode = launchMode switch {
            LaunchModeOverride.Production => LaunchMode.Production,
            LaunchModeOverride.Debug => LaunchMode.Debug,
            _ => LaunchSettings.Resolve(),
        };
        Debug.Log($"[GameStartup] Вариант запуска: {Mode}");
        configDatabase.RebuildCache(Mode == LaunchMode.Debug);

        var compositionRoot = new GameCompositionRoot(configDatabase, Simulation.TickRate);
        InitializeBases(compositionRoot.Simulation);
        InitializeCamera(compositionRoot.Simulation);

        var runner = gameObject.AddComponent<SimulationRunner>();
        runner.Initialize(compositionRoot.Simulation, compositionRoot.TickManager);

        var playerCommandProcessor = new PlayerCommandProcessor(compositionRoot.Simulation);
        var playerUi = Instantiate(playerUiPrefab);
        var playerInputController = playerUi.GetComponent<PlayerInputController>();
        playerInputController.Initialize(playerCommandProcessor);

        var playerUiView = playerUi.GetComponent<PlayerUiView>();
        playerUiView.Bind(configDatabase);

        var presenter = gameObject.AddComponent<FramePresenter>();
        presenter.Initialize(compositionRoot.Simulation, playerUiView);

        InitializeDeployment(compositionRoot.Simulation, playerInputController, presenter);
        InitializeBuildings(compositionRoot.Simulation, playerInputController);

        if (Mode == LaunchMode.Debug) {
            // Дебаг-меню управления ИИ и тестовые сценарии (F1)
            var debugMenu = gameObject.AddComponent<AiDebugMenu>();
            debugMenu.Initialize(compositionRoot.Simulation, configDatabase);
        }

        InitializeGridRenderer(compositionRoot.Simulation);

        DontDestroyOnLoad(gameObject);
    }

    /** Рука с карточками купленных юнитов и перетаскивание юнитов на поле. */
    private void InitializeDeployment(Simulation simulation, PlayerInputController input, FramePresenter presenter) {
        var dragObject = new GameObject("DeploymentDrag");
        dragObject.transform.SetParent(transform, false);
        var drag = dragObject.AddComponent<DeploymentDragController>();
        drag.Initialize(simulation, input);

        var handObject = new GameObject("PlayerHand");
        handObject.transform.SetParent(transform, false);
        var hand = handObject.AddComponent<HandView>();
        hand.Initialize(configDatabase, drag);
        drag.SetHandView(hand);
        presenter.SetHandView(hand);
    }

    /** Здания на базах и их внутренний интерфейс. */
    private void InitializeBuildings(Simulation simulation, PlayerInputController input) {
        var dialogObject = new GameObject("BuildingDialog");
        dialogObject.transform.SetParent(transform, false);
        var dialog = dialogObject.AddComponent<BuildingDialogView>();
        dialog.Initialize(simulation, input);

        var viewObject = new GameObject("BaseBuildings");
        viewObject.transform.SetParent(transform, false);
        var view = viewObject.AddComponent<BaseBuildingsView>();
        view.Initialize(simulation, dialog);

        var inspectObject = new GameObject("Inspect");
        inspectObject.transform.SetParent(transform, false);
        inspectObject.AddComponent<InspectView>().Initialize(simulation, view);

        var statsObject = new GameObject("BattleStats");
        statsObject.transform.SetParent(transform, false);
        statsObject.AddComponent<BattleStatsView>().Initialize(simulation);

        var resourcesObject = new GameObject("ResourceBar");
        resourcesObject.transform.SetParent(transform, false);
        resourcesObject.AddComponent<ResourceBarView>().Initialize(simulation);
    }

    private void InitializeGridRenderer(Simulation simulation) {
        var rendererObject = new GameObject("BattleGrid");
        var renderer = rendererObject.AddComponent<BattleGridRenderer>();
        renderer.Initialize(simulation.Grid);
    }

    private void InitializeBases(Simulation simulation) {
        var count = 2;
        var grid = simulation.Grid;

        for (var i = 0; i < count; i++) {
            var config = configDatabase.GetConfig<BaseConfig>(configDatabase.Epoches[0], EntityType.Type1);
            var baseRadius = BaseBoundsUtility.GetRadius(config);
            var state = new BaseState {
                Id = simulation.Frame.GenerateEntityId(),
                Team = (Team)i,
                ConfigId = config.id,
                Position = grid.GetBasePosition((Team)i, baseRadius),
                Health = config.startHealth,
                MaxHealth = config.startHealth,
                Epoch = configDatabase.Epoches[0],
                Resources = config.startResources,
                ResourcesToUpgrade = config.upgradeCost,
                Slots = new Slot[config.slotPositions.Length],
            };
            for (int j = 0; j < state.Slots.Length; j++) {
                state.Slots[j] = new Slot();
            }

            state.Slots[0].IsActive = true;

            simulation.Frame.AddBase(state);
        }
    }

    private void InitializeCamera(Simulation simulation) {
        var camera = Camera.main;
        if (camera == null) return;

        var gridBounds = simulation.Grid.GetWorldBounds();
        // Камера должна доставать до зданий на базах
        foreach (var pair in simulation.Frame.Bases) {
            var buildings = simulation.Frame.Layout.GetBounds(pair.Value);
            gridBounds = Rect.MinMaxRect(
                Mathf.Min(gridBounds.xMin, buildings.xMin), Mathf.Min(gridBounds.yMin, buildings.yMin),
                Mathf.Max(gridBounds.xMax, buildings.xMax), Mathf.Max(gridBounds.yMax, buildings.yMax));
        }

        var boundsCenter = gridBounds.center;
        var boundsSize = gridBounds.size + Vector2.one * (cameraPadding * 2f);

        var controller = camera.GetComponent<CameraPanZoom>();
        if (controller == null) {
            controller = camera.gameObject.AddComponent<CameraPanZoom>();
        }

        controller.SetBounds(boundsCenter, boundsSize);
        controller.Configure(cameraPitch, cameraYaw, cameraOrthographicSize);
        controller.Focus(boundsCenter);
    }
}