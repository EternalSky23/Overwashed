using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the whole MainGame level in code: two rooms, stations, player, managers and HUD.
///
///   FRONT DESK (外場, x ≈ -50 … -30)             WORKSHOP (內場, x ≈ -10 … 10)
///   customers come in from the street,           washers, dryer, dry cleaner, hand wash, rack,
///   drop clothes on the counter, wait on         stain remover, iron, fold, Repair Bench,
///   chairs, pick up the finished clothes.        tables, trash.
///   Door in the back wall of the front desk  ⇄  doorway in the bottom wall of the workshop (screen fades, camera switches room).
///
/// All timings come from Assets/Resources/Data/Balance.asset (BalanceConfig).
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    [Header("Third-party art (optional, see README)")]
    [Tooltip("Use downloaded pixel art from Assets/ThirdParty/Resources/Art when it exists.")]
    [SerializeField] private bool useThirdPartyArt = true;
    [Tooltip("Townsfolk character used for the player (Baker, Waiter, Woman, Teen, ...).")]
    [SerializeField] private string playerCharacter = "Mailman";

    [Header("Tutorial")]
    [Tooltip("Show the tutorial at every round start (otherwise only the first time).")]
    [SerializeField] private bool alwaysShowTutorial = false;

    [Header("Layout")]
    private static readonly Vector2 PlayerStart = new Vector2(-37f, 1.6f); // front desk (not serialized: old scenes kept a workshop spot)

    public static readonly Vector2 ExtraWasherSpot = new Vector2(-9.1f, 2.5f);
    public static readonly Vector2 CoffeeSpot = new Vector2(-48.6f, -1.9f);

    // References (handy for debugging / AutoShot / NPCs)
    /// <summary>Drop-off counter (left): customers queue, E takes orders, received clothes wait here.</summary>
    public CounterStation Counter { get; private set; }
    /// <summary>Pickup counter (right): finished clothes are delivered here, returning customers queue here.</summary>
    public CounterStation PickupCounter { get; private set; }
    public List<Station> Stations { get; } = new List<Station>();
    public List<TableStation> Tables { get; } = new List<TableStation>();
    public MachineStation WasherA { get; private set; }
    public MachineStation WasherB { get; private set; }
    public MachineStation WasherC { get; private set; }
    public MachineStation Dryer { get; private set; }
    public MachineStation DryCleaner { get; private set; }
    public HandWashStation HandWash { get; private set; }
    public DryingRackStation Rack { get; private set; }
    public HoldWorkStation StainStation { get; private set; }
    public IronStation IronBoard { get; private set; }
    public HoldWorkStation FoldTable { get; private set; }
    public HoldWorkStation RepairBench { get; private set; }
    public TrashStation Trash { get; private set; }
    public TableStation FrontTable { get; private set; }
    public RoomManager Rooms { get; private set; }

    private static BalanceConfig B => GameData.Balance;

    private void Awake()
    {
        Time.timeScale = 1f;

        if (GameManager.Instance == null)
        {
            new GameObject("GameManager").AddComponent<GameManager>();
        }

        ThirdPartyArt.Enabled = useThirdPartyArt;
        PlayerController.CharacterName = playerCharacter;
        var fit = SetupCamera();
        SetupLight();
        BuildFrontRoom();
        BuildBackRoom();
        BuildBackStations();
        BuildFrontStations();
        RegisterPacing();

        var player = new GameObject("Player");
        player.transform.position = PlayerStart;
        player.AddComponent<PlayerController>();

        var hud = new GameObject("HUD").AddComponent<HUD>();
        hud.Build();

        Rooms = new GameObject("RoomManager").AddComponent<RoomManager>();
        Rooms.Init(fit);

        var orders = new GameObject("OrderManager").AddComponent<OrderManager>();
        orders.Init(Counter, PickupCounter);

        var events = new GameObject("RandomEventManager").AddComponent<RandomEventManager>();
        events.Init(RoomManager.Entrance, new[]
        {
            new Vector2(-5.5f, -3.4f), new Vector2(-0.2f, 0.9f), new Vector2(5.5f, -1.2f),
            new Vector2(3.6f, 0.6f), new Vector2(-3.6f, 0.9f), new Vector2(7.5f, 0.6f),
        }, Stations);

        new GameObject("ShopManager").AddComponent<ShopManager>().Init(this);

        if (DebugTools.HasArg("-selftest")) DebugTools.RunSelfTest();

        GameManager.Instance.ResetGame();
        AudioManager.PlayBgm(AudioManager.Bgm.Game);

        var debug = gameObject.AddComponent<DebugTools>(); // cheat keys F1-F4 in development builds
        if (DebugTools.HasArg("-autoshot")) debug.StartGameShots(this);
        if (DebugTools.HasArg("-playtest")) debug.StartPlaytest(this);

        // 新手教學: show automatically the first time a round is started (time paused until closed)
        bool automated = DebugTools.HasArg("-autoshot") || DebugTools.HasArg("-playtest");
        if (!automated && (alwaysShowTutorial || !TutorialPanel.HasBeenSeen))
        {
            TutorialPanel.Open(true);
        }
    }

    private CameraFit SetupCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
        }
        cam.orthographic = true;
        // size / position are computed so the room fits between the HUD bands at any aspect ratio
        var fit = cam.GetComponent<CameraFit>();
        if (fit == null) fit = cam.gameObject.AddComponent<CameraFit>();
        cam.backgroundColor = new Color(0.12f, 0.1f, 0.16f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        return fit;
    }

    private void SetupLight()
    {
        // URP 2D renderer: sprites need a global light to be visible
        if (FindObjectOfType<Light2D>() != null) return;
        var go = new GameObject("Global Light 2D");
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.intensity = 1f;
        light.color = Color.white;
    }

    // ---------------- rooms ----------------

    private static SpriteRenderer Deco(string name, string sprite, Vector2 pos, int order, float scale = 1f)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get(sprite);
        sr.sortingOrder = order;
        sr.transform.position = pos;
        sr.transform.localScale = Vector3.one * scale;
        return sr;
    }

    private static void Walls(Rect r)
    {
        float cx = r.center.x;
        MakeWall(new Vector2(cx, 4.0f), new Vector2(22f, 1f));
        MakeWall(new Vector2(cx, -6.0f), new Vector2(22f, 1f));
        MakeWall(new Vector2(r.xMin - 0.4f, -1f), new Vector2(1f, 12f));
        MakeWall(new Vector2(r.xMax + 0.4f, -1f), new Vector2(1f, 12f));
    }

    private void BuildFrontRoom()
    {
        var r = RoomManager.FrontBounds;
        float cx = r.center.x;
        Deco("FrontFloor", "floor_front", new Vector2(cx, -1f), -100);
        Deco("FrontWall", "wall", new Vector2(cx, 4f), -99);
        Walls(r);
        // shop sign on the left part of the back wall (the door to the workshop is in the middle)
        var sign = WorldText.Create(null, Vector2.zero, "OVERWASHED  ·  FRONT DESK", 0.36f, new Color(1f, 0.92f, 0.55f), 30);
        sign.transform.position = new Vector2(cx - 5.4f, 4.05f);

        // street entrance at the bottom
        Deco("Doormat", "doormat", RoomManager.Entrance + new Vector2(0f, 0.25f), -98, 1.6f);
        var lbl = WorldText.Create(null, Vector2.zero, "ENTRANCE", 0.26f, new Color(1f, 0.95f, 0.8f), 30);
        lbl.transform.position = RoomManager.Entrance + new Vector2(0f, 0.85f);

        // chairs + plants
        // chair = back rest + seat + front edge, all drawn behind a seated customer (their shins hang in front)
        foreach (var c in Customer.ChairPositions())
        {
            var back = Deco("Chair", "chair_back", c, 3);
            Deco("ChairFront", "chair_front", c, 4).transform.SetParent(back.transform, true);
            Fx.AddShadow(back.transform, new Vector2(0.04f, -0.5f), 1.05f, 1);
        }
        foreach (var pos in new[] { new Vector2(r.xMin + 0.8f, -4.6f), new Vector2(r.xMax - 0.8f, -4.6f), new Vector2(r.xMin + 0.8f, 2.9f) })
        {
            var plant = Deco("Plant", "plant", pos, 4);
            Fx.AddShadow(plant.transform, new Vector2(0.08f, -0.6f), 0.85f, 1);
        }

        // door to the workshop in the middle of the back wall
        DoorPortal.Create(RoomManager.FrontDoor, new Vector2(1.2f, 0.8f), "door_back", new Vector2(0f, 0.55f), "WORKSHOP ↑", new Vector2(2.3f, 1.05f));
    }

    private void BuildBackRoom()
    {
        var r = RoomManager.BackBounds;
        Deco("Floor", "floor", new Vector2(r.center.x, -1f), -100);
        Deco("Wall", "wall", new Vector2(r.center.x, 4f), -99);
        Walls(r);
        // doorway in the middle of the bottom wall, back to the front desk
        DoorPortal.Create(RoomManager.BackDoor, new Vector2(1.8f, 0.5f), "doorway", new Vector2(0f, -0.05f), "FRONT DESK ↓", new Vector2(0f, 0.75f));
    }

    private static void MakeWall(Vector2 pos, Vector2 size)
    {
        var go = new GameObject("WallCollider");
        go.transform.position = pos;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    // ---------------- stations ----------------

    private T NewStation<T>(string name, Vector2 pos) where T : Station
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var st = go.AddComponent<T>();
        Stations.Add(st);
        return st;
    }

    private MachineStation NewMachine(string title, string sprite, MachineKind kind, float time, Vector2 pos)
    {
        var m = NewStation<MachineStation>(title, pos);
        m.Setup(title, sprite, new Vector2(1.4f, 1.4f));
        m.Init(kind, time, B.machineOverdue);
        return m;
    }

    private TableStation NewTable(Vector2 pos)
    {
        var t = NewStation<TableStation>("Table", pos);
        t.Setup("Table", "table", new Vector2(1.2f, 1.2f));
        t.Init();
        Tables.Add(t);
        return t;
    }

    /// <summary>
    /// Workshop laid out along the work flow (prof. feedback: don't make the player run across the room for nothing).
    /// The doorway is in the middle of the bottom wall: the FIRST step for stained clothes (Stain Remover) is just left
    /// of it and the LAST step (Fold &amp; Pack) just right of it, with the Iron next to the fold table.
    /// Washing / drying machines line the top wall, tables form an island in the middle.
    /// </summary>
    private void BuildBackStations()
    {
        // ---- top row (against the wall): wash -> dry, left to right ----
        WasherA = NewMachine("Washer", "washer", MachineKind.Washer, B.washerTime, new Vector2(-7.4f, 2.5f));
        WasherB = NewMachine("Washer", "washer", MachineKind.Washer, B.washerTime, new Vector2(-5.4f, 2.5f));
        Dryer = NewMachine("Dryer", "dryer", MachineKind.Dryer, B.dryerTime, new Vector2(-3.4f, 2.5f));
        DryCleaner = NewMachine("Dry Cleaner", "drycleaner", MachineKind.DryCleaner, B.dryCleanTime, new Vector2(-1.2f, 2.5f));

        HandWash = NewStation<HandWashStation>("HandWash", new Vector2(1.1f, 2.5f));
        HandWash.Setup("Hand Wash", "handwash", new Vector2(1.5f, 1.4f));
        HandWash.Init(B.scrubPerPress);

        Rack = NewStation<DryingRackStation>("DryingRack", new Vector2(4.1f, 2.6f));
        Rack.Setup("Drying Rack", "rack", new Vector2(2.6f, 1.2f));
        Rack.Init(B.airDryTime);

        // ---- next to the doorway: first step (stain) on the left, last steps (iron -> fold) on the right ----
        StainStation = NewStation<HoldWorkStation>("StainRemover", new Vector2(-2.3f, -3.9f));
        StainStation.Setup("Stain Remover", "stainstation", new Vector2(1.4f, 1.4f));
        StainStation.Init(ProcessStep.StainRemoval, B.stainRemoveTime);

        FoldTable = NewStation<HoldWorkStation>("FoldTable", new Vector2(2.3f, -3.9f));
        FoldTable.Setup("Fold & Pack", "fold", new Vector2(1.4f, 1.4f));
        FoldTable.Init(ProcessStep.Fold, B.foldTime);

        IronBoard = NewStation<IronStation>("IronBoard", new Vector2(5.2f, -3.7f));
        IronBoard.Setup("Ironing Board", "iron", new Vector2(1.8f, 1.2f));
        IronBoard.Init(B.ironFillTime, B.ironZoneMin, B.ironZoneMax);

        // ---- left: repair bench (mistakes are fixed here instead of throwing the cloth away) ----
        RepairBench = NewStation<HoldWorkStation>("RepairBench", new Vector2(-8.4f, -3.7f));
        RepairBench.Setup("Repair Bench", "repair", new Vector2(1.4f, 1.4f));
        RepairBench.InitRepair(B.repairTime);

        // ---- middle: tables ----
        NewTable(new Vector2(-5.2f, -0.6f));
        NewTable(new Vector2(-2.0f, -0.6f));
        NewTable(new Vector2(1.6f, -0.6f));

        // ---- trash in the far corner ----
        Trash = NewStation<TrashStation>("Trash", new Vector2(8.6f, -3.9f));
        Trash.Setup("Trash", "trash", new Vector2(1f, 1.1f));
    }

    private void BuildFrontStations()
    {
        // two counters side by side: Drop-off (left, its line runs right from its bell) and Pickup (right)
        const float dropW = 7f, pickW = 5f;
        Counter = NewStation<CounterStation>("Counter", new Vector2(-43.6f, -0.5f));
        Counter.Setup("Drop-off", "counter_h", new Vector2(dropW, 1.75f));
        Counter.InitRow(5, 1.25f, dropW);

        PickupCounter = NewStation<CounterStation>("PickupCounter", new Vector2(-34.6f, -0.5f));
        PickupCounter.Setup("Pickup", "counter_pickup", new Vector2(pickW, 1.75f));
        PickupCounter.InitRow(3, 1.3f, pickW, true);

        // rails fill the gaps (wall - drop-off - pickup - wall): customers stay in front, staff behind
        var r = RoomManager.FrontBounds;
        float dropL = Counter.transform.position.x - dropW / 2f, dropR = Counter.transform.position.x + dropW / 2f;
        float pickL = PickupCounter.transform.position.x - pickW / 2f, pickR = PickupCounter.transform.position.x + pickW / 2f;
        RailSegment(r.xMin + 0.05f, dropL);
        RailSegment(dropR, pickL);
        RailSegment(pickR, r.xMax - 0.05f);

        // a shelf behind the counter to park finished clothes
        FrontTable = NewTable(new Vector2(-44.6f, 2.3f));
    }

    private void RailSegment(float x0, float x1)
    {
        if (x1 - x0 < 0.05f) return;
        RailRow(x0, x1);
        MakeWall(new Vector2((x0 + x1) / 2f, -0.6f), new Vector2(x1 - x0, 0.35f));
    }

    /// <summary>Rail pieces exactly filling [x0, x1] (stretched a little so both sides look the same).</summary>
    private static void RailRow(float x0, float x1)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(x1 - x0));
        float w = (x1 - x0) / n;
        for (int i = 0; i < n; i++)
        {
            var sr = Deco("Rail", "rail", new Vector2(x0 + (i + 0.5f) * w, -0.6f), 2);
            sr.transform.localScale = new Vector3(w, 1f, 1f);
            Fx.AddShadow(sr.transform, new Vector2(0f, -0.18f), 1f, 1);
        }
    }

    /// <summary>Tell the pacing model where every step happens.</summary>
    private void RegisterPacing()
    {
        PacingModel.SetCounter(Counter.transform.position);
        PacingModel.SetStation(ProcessStep.StainRemoval, StainStation.transform.position);
        PacingModel.SetStation(ProcessStep.MachineWash, WasherB.transform.position);
        PacingModel.SetStation(ProcessStep.HandWash, HandWash.transform.position);
        PacingModel.SetStation(ProcessStep.DryClean, DryCleaner.transform.position);
        PacingModel.SetStation(ProcessStep.MachineDry, Dryer.transform.position);
        PacingModel.SetStation(ProcessStep.AirDry, Rack.transform.position);
        PacingModel.SetStation(ProcessStep.Iron, IronBoard.transform.position);
        PacingModel.SetStation(ProcessStep.Fold, FoldTable.transform.position);
    }

    // ---------------- shop purchases ----------------

    public void AddExtraWasher()
    {
        if (WasherC != null) return;
        WasherC = NewMachine("Washer", "washer", MachineKind.Washer, B.washerTime, ExtraWasherSpot);
        Fx.Burst(ExtraWasherSpot, new Color(0.6f, 0.9f, 1f), 16, 3f);
    }

    public void AddCoffeeCorner()
    {
        var c = Deco("Coffee", "coffee", CoffeeSpot, 3, 1.3f);
        Fx.AddShadow(c.transform, new Vector2(0f, -0.65f), 1.2f, 2);
        var t = WorldText.Create(c.transform, new Vector2(0f, 1.0f), "Free coffee", 0.22f, new Color(1f, 0.9f, 0.7f), 30);
        t.transform.localScale = Vector3.one / 1.3f;
        Fx.Burst(CoffeeSpot, new Color(1f, 0.85f, 0.5f), 12, 2f);
    }
}
