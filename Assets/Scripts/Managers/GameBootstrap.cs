using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the whole MainGame level in code: two rooms, stations, player, managers and HUD.
///
///   FRONT DESK (外場, x ≈ -50 … -30)             WORKSHOP (內場, x ≈ -10 … 10)
///   customers come in from the street,           washers, dryer, dry cleaner, hand wash, rack,
///   drop clothes on the counter, come back       Fix Bench, iron, fold,
///   and pick up the finished clothes.            tables.
///   Door in the back wall of the front desk  ⇄  doorway in the bottom wall of the workshop (a real opening: walk through it, the camera slides to the other room).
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
    private static readonly Vector2 PlayerStart = RoomManager.Front(3f, 1.6f); // front desk (not serialized: old scenes kept a workshop spot)

    public static readonly Vector2 ExtraWasherSpot = new Vector2(-9.1f, 2.5f);
    public static readonly Vector2 CoffeeSpot = RoomManager.Front(-8.6f, -1.9f);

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
    /// <summary>The Fix Bench: stains are scrubbed off and defects mended here.</summary>
    public HoldWorkStation FixBench { get; private set; }
    public IronStation IronBoard { get; private set; }
    public HoldWorkStation FoldTable { get; private set; }
    public ExtinguisherStand ExtStand { get; private set; }
    public BagRackStation BagRack { get; private set; }
    public BreakerBoxStation Breaker { get; private set; }
    public TableStation FrontTable { get; private set; }
    /// <summary>The automatic glass door of the street entrance.</summary>
    public SwingDoor SwingDoor { get; private set; }
    public EntranceDoor StreetDoor { get; private set; }
    public RoomManager Rooms { get; private set; }

    private static BalanceConfig B => GameData.Balance;

    // where the stations that are not there every day stand (the pacing model needs the spots on every day)
    private static readonly Vector2 HandWashPos = new Vector2(1.1f, 2.5f);
    private static readonly Vector2 DryCleanerPos = new Vector2(-1.2f, 2.5f);
    private static readonly Vector2 RackPos = new Vector2(4.9f, 2.6f);
    private static readonly Vector2 BreakerPos = new Vector2(9.15f, 1.2f);
    private static readonly Vector2 IronPos = new Vector2(8.1f, -3.7f); // against the right wall, clear of the Bag Hooks

    /// <summary>The stations a day needs (only those are built, so a day shows nothing it does not use).</summary>
    public struct DayStations
    {
        public bool HandWash;   // sweaters
        public bool DryCleaner; // suits
        public bool Rack;       // shirts, sweaters
        public bool Iron;       // shirts, suits
        public bool BagRack;    // orders of several clothes
        public bool Breaker;    // days with power cuts
    }

    /// <summary>What a day needs; free play (null) and the endless mode have everything.</summary>
    public static DayStations StationsFor(DayConfig day)
    {
        if (day == null || day.endless)
            return new DayStations { HandWash = true, DryCleaner = true, Rack = true, Iron = true, BagRack = true, Breaker = true };
        bool shirt = day.shirtFrom >= 0f, sweater = day.sweaterFrom >= 0f, suit = day.suitFrom >= 0f;
        return new DayStations
        {
            HandWash = sweater,
            DryCleaner = suit,
            Rack = shirt || sweater,
            Iron = shirt || suit,
            BagRack = day.twoClothFrom >= 0f || day.threeClothFrom >= 0f,
            Breaker = day.power,
        };
    }

    /// <summary>The stations of the day being played.</summary>
    public static DayStations Today => StationsFor(GameData.Day);

    private void Awake()
    {
        Time.timeScale = 1f;

        if (GameManager.Instance == null)
        {
            new GameObject("GameManager").AddComponent<GameManager>();
        }

        // tests and screenshots: free play (everything, the long round) and their own saved-progress keys.
        // Set before the stations are built: which stations there are depends on the day.
        bool eventTest = DebugTools.HasArg("-eventtest");
        if (eventTest || DebugTools.HasArg("-selftest") || DebugTools.HasArg("-playtest") || DebugTools.HasArg("-autoshot") || DebugTools.HasArg("-dayshot"))
        {
            GameData.FreePlay = true;
            GameData.Endless = false;
            DayProgress.KeyPrefix = "overwashed_test_day";
        }
        // -dayshot N: a screenshot of day N's workshop (only the stations that day needs)
        int shotDay = DebugTools.DayShotIndex;
        if (shotDay >= 0) { GameData.FreePlay = false; GameData.DayIndex = shotDay; }

        ThirdPartyArt.Enabled = useThirdPartyArt;
        PlayerController.CharacterName = playerCharacter;
        var fit = SetupCamera();
        SetupLight();
        BuildFrontRoom();
        BuildBackRoom();
        BuildBackStations();
        BuildFrontStations();
        RegisterPacing();

        PlayerController.Spawn(0, PlayerStart);
        // two players on one keyboard: P2 starts next to P1
        if (GameData.Players > 1) PlayerController.Spawn(1, PlayerStart + new Vector2(-1.3f, 0f));

        var hud = new GameObject("HUD").AddComponent<HUD>();
        hud.Build();

        Rooms = new GameObject("RoomManager").AddComponent<RoomManager>();
        Rooms.Init(fit);

        var orders = new GameObject("OrderManager").AddComponent<OrderManager>();
        orders.Init(Counter, PickupCounter);

        var events = new GameObject("RandomEventManager").AddComponent<RandomEventManager>();
        events.Init(RoomManager.Entrance, new[]
        {
            new Vector2(-5.5f, -3.4f), new Vector2(-0.2f, 0.9f), new Vector2(1.8f, -1.0f),
            new Vector2(3.6f, 0.6f), new Vector2(-3.6f, 0.9f), new Vector2(7.5f, 0.6f),
        }, Stations);

        new GameObject("ShopManager").AddComponent<ShopManager>().Init(this);

        if (DebugTools.HasArg("-selftest")) DebugTools.RunSelfTest();

        GameManager.Instance.ResetGame();
        AudioManager.PlayBgm(AudioManager.Bgm.Game);

        gameObject.AddComponent<EventHotkeys>(); // number keys: start random event N at once (tests, demos)
        var debug = gameObject.AddComponent<DebugTools>(); // cheat keys F1-F4 in development builds
        if (DebugTools.HasArg("-autoshot")) debug.StartGameShots(this);
        if (shotDay >= 0) debug.StartDayShot(shotDay);
        if (DebugTools.HasArg("-playtest")) debug.StartPlaytest(this);
        if (eventTest) debug.StartCoroutine(DebugTools.LaundryEventTest(this));

        // 新手教學: show automatically the first time a round is started (time paused until closed)
        bool automated = eventTest || DebugTools.HasArg("-autoshot") || DebugTools.HasArg("-playtest");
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

    /// <summary>The four walls of a room, with an opening of width gap at x in the bottom / top wall where asked.</summary>
    private static void Walls(Rect r, float? bottomDoor, float bottomGap, float? topDoor, float topGap)
    {
        WallRow(r, r.yMax - 0.55f, topDoor, topGap);
        WallRow(r, r.yMin - 0.4f, bottomDoor, bottomGap);
        MakeWall(new Vector2(r.xMin - 0.4f, r.center.y - 0.475f), new Vector2(1f, 12f));
        MakeWall(new Vector2(r.xMax + 0.4f, r.center.y - 0.475f), new Vector2(1f, 12f));
    }

    private static void WallRow(Rect r, float y, float? doorX, float gap)
    {
        float cx = r.center.x;
        if (doorX == null) { MakeWall(new Vector2(cx, y), new Vector2(22f, 1f)); return; }
        float l = cx - 11f, rr = cx + 11f, a = doorX.Value - gap / 2f, b = doorX.Value + gap / 2f;
        MakeWall(new Vector2((l + a) / 2f, y), new Vector2(a - l, 1f));
        MakeWall(new Vector2((b + rr) / 2f, y), new Vector2(rr - b, 1f));
    }

    private void BuildFrontRoom()
    {
        var r = RoomManager.FrontBounds;
        float cx = r.center.x;
        Deco("FrontFloor", "floor_front", new Vector2(cx, r.yMin + 4.6f), -100);
        Deco("FrontWall", "wall_front", new Vector2(cx, r.yMax - 0.55f), -99);
        // on the wall, clear of the door (middle): windows, clock and price board
        float wy = r.yMax - 0.5f;
        Deco("WallWindow", "deco_window", new Vector2(cx - 6.6f, wy), -98);
        Deco("WallWindow", "deco_window", new Vector2(cx - 4.0f, wy), -98);
        WallClock.Create(new Vector2(cx + 4.3f, wy));
        Deco("PriceBoard", "deco_prices", new Vector2(cx + 6.9f, wy), -98);
        // street entrance in the bottom wall, the doorway up into the workshop in the middle of the back wall
        Walls(r, RoomManager.Entrance.x, EntranceGap, RoomManager.FrontDoor.x, RoomManager.RoomDoorGap);

        // street entrance at the bottom: an automatic glass sliding door in an opening of the bottom wall
        StreetDoor = EntranceDoor.Create(RoomManager.Entrance.x, r.yMin);

        // plants
        foreach (var pos in new[] { new Vector2(r.xMin + 0.8f, r.yMin + 1.0f), new Vector2(r.xMax - 0.8f, r.yMin + 1.0f) })
        {
            var plant = Deco("Plant", "plant", pos, 4);
            Crowd.RegisterProp(plant);
            Fx.AddShadow(plant.transform, new Vector2(0.08f, -0.6f), 0.85f, 1);
        }

        // door to the workshop in the middle of the back wall
        // a double swing door in the opening up to the workshop (staff only)
        // the opening is a short corridor through the wall, the café swing door at its front desk end
        // the top of the wall (between its face and the workshop floor): a cap, cut by the corridor
        // (the wall picture ends 0.05 under the room's top, the workshop floor starts 0.1 above it)
        var cap = Deco("WallCap", "white", new Vector2(cx, r.yMax + 0.025f), -98);
        cap.color = new Color(0.38f, 0.28f, 0.22f);
        cap.transform.localScale = new Vector3(20f, 0.17f, 1f); // as wide as the wall picture
        Deco("Corridor", "corridor", new Vector2(RoomManager.FrontDoor.x, r.yMax - 1.05f + PixelArt.CorridorH / 32f), -97);
        SwingDoor = global::SwingDoor.Create(RoomManager.FrontDoor.x, r.yMax - 1.05f);
    }

    private void BuildBackRoom()
    {
        var r = RoomManager.BackBounds;
        Deco("Floor", "floor", new Vector2(r.center.x, -1f), -100);
        Deco("Wall", "wall", new Vector2(r.center.x, 4f), -99);
        // Keep the left windows together, with the shelf to the right of the clock.
        float wy = 4.06f;
        Deco("WallShelf", "deco_shelf", new Vector2(6.8f, wy), -98, 0.88f);
        Deco("WallWindow", "deco_window", new Vector2(-6.4f, wy), -98);
        WallClock.Create(new Vector2(4.3f, wy));
        Deco("WallWindow", "deco_window", new Vector2(-3.8f, wy), -98);
        Walls(r, RoomManager.BackDoor.x, RoomManager.RoomDoorGap, null, 0f);
        // the opening in the middle of the bottom wall leads straight down through the swing door to the front desk
        Deco("DoorMat", "doormat", new Vector2(RoomManager.BackDoor.x, r.yMin + 0.32f), -98);
        // Match RandomEventManager: free play allows every event.
        var day = GameData.Day;
        if (day == null || day.Allows(RandomEventManager.EventKind.Foam))
            Deco("FloorDrain", "floor_drain", FoamBurst.Drain, -98);
    }

    private static GameObject MakeWall(Vector2 pos, Vector2 size)
    {
        var go = new GameObject("WallCollider");
        go.transform.position = pos;
        go.AddComponent<BoxCollider2D>().size = size;
        return go;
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
    /// The doorway is in the middle of the bottom wall: the Fix Bench (stains first, and every mistake) is just left
    /// of it and the LAST step (the Pack station, where every cloth is bagged) just right of it, with the Iron next to the fold table.
    /// Washing / drying machines line the top wall, two tables in the middle-left (wash side), one on the right (iron / Pack side).
    /// </summary>
    private void BuildBackStations()
    {
        // ---- top row (against the wall): wash -> dry, left to right ----
        WasherA = NewMachine("Washer", "washer", MachineKind.Washer, B.washerTime, new Vector2(-7.4f, 2.5f));
        WasherB = NewMachine("Washer", "washer", MachineKind.Washer, B.washerTime, new Vector2(-5.4f, 2.5f));
        Dryer = NewMachine("Dryer", "dryer", MachineKind.Dryer, B.dryerTime, new Vector2(-3.4f, 2.5f));
        // stations only some days need (a new one appears the day its cloth comes; see StationsFor)
        var today = Today;
        if (today.DryCleaner)
            DryCleaner = NewMachine("Dry Cleaner", "drycleaner", MachineKind.DryCleaner, B.dryCleanTime, DryCleanerPos);

        if (today.HandWash)
        {
            HandWash = NewStation<HandWashStation>("HandWash", HandWashPos);
            HandWash.Setup("Hand Wash", "handwash", new Vector2(1.5f, 1.4f));
            HandWash.Init(B.scrubPerPress);
        }

        // a long rack (four hangers), so it reaches further right than the other machines
        if (today.Rack)
        {
            Rack = NewStation<DryingRackStation>("DryingRack", RackPos);
            float rackW = ThirdPartyArt.RackWidth();
            Rack.Setup("Clothesline", "rack", new Vector2(rackW > 0f && !ThirdPartyArt.UsesRackFrame ? rackW + 0.45f : 3.4f, 1.2f));
            Rack.Init(B.airDryTime);
        }

        // ---- next to the doorway: first step (stain) on the left, last steps (iron -> fold) on the right ----
        // the Fix Bench takes every cloth with a problem: a stain (scrub it off) or a defect (mend it)
        FixBench = NewStation<HoldWorkStation>("FixBench", new Vector2(-3.6f, -3.9f));
        // deeper towards the front (PixelArt.FixBenchFront): the label and the shadow go below that
        float fixFront = PixelArt.FixBenchFront / 16f;
        FixBench.Setup("Fix Bench", "fixbench", new Vector2(1.9f, 1.4f + fixFront * 2f));
        // On the new bench the sewing machine sticks up 23 px above the tabletop.
        // Keep the front edge fixed and let the player's toes reach the tabletop at the back.
        var fixSprite = FixBench.GetComponent<SpriteRenderer>().sprite;
        float rear = fixSprite != null && fixSprite.texture.name == "ground_Fix_Bench" ? 0.30f : 0.7f;
        float front = -0.7f - fixFront;
        FixBench.Collider.size = new Vector2(1.9f, rear - front);
        FixBench.Collider.offset = new Vector2(0f, (rear + front) * 0.5f);
        FixBench.InitFix(B.stainRemoveTime, B.repairTime);

        FoldTable = NewStation<HoldWorkStation>("FoldTable", new Vector2(3.6f, -3.9f));
        FoldTable.Setup("Pack", "fold", new Vector2(1.4f, 1.4f));
        FoldTable.Init(ProcessStep.Fold, B.foldTime);

        // orders of several clothes come together here, next to the Pack station
        if (today.BagRack)
        {
            BagRack = NewStation<BagRackStation>("BagRack", new Vector2(5.75f, -3.95f));
            BagRack.Setup("Bag Hooks", "bag_rack", new Vector2(2.2f, 1.2f));
            BagRack.Init();
        }

        if (today.Iron)
        {
            IronBoard = NewStation<IronStation>("IronBoard", IronPos);
            IronBoard.Setup("Ironing Board", "iron", new Vector2(1.8f, 1.2f));
            IronBoard.Init(B.ironFillTime, B.ironZoneMin, B.ironZoneMax);
        }

        // the fire extinguisher, against the left wall halfway down the workshop
        ExtStand = NewStation<ExtinguisherStand>("ExtinguisherStand", new Vector2(-9.15f, -0.6f));
        ExtStand.Setup("Extinguisher", "ext_stand", new Vector2(0.75f, 1.1f));
        ExtStand.Init();

        // the breaker box against the right wall (days with power cuts)
        if (today.Breaker)
        {
            Breaker = NewStation<BreakerBoxStation>("BreakerBox", BreakerPos);
            Breaker.Setup("Breaker", "breaker", new Vector2(0.75f, 1.1f));
            Breaker.Init();
        }
        PowerCut.Create();
        FocusTime.Create();
        DoorBellBubble.Create();
        LavenderHaze.Create();
        BlindSteam.Create();
        StaticCling.Create();

        // ---- middle: tables ----
        NewTable(new Vector2(-5.2f, -0.6f));
        NewTable(new Vector2(-2.0f, -0.6f));
        // right side: a spot to park clothes between the rack and the iron / Pack (the end of the flow)
        NewTable(new Vector2(5.4f, -0.8f));
        // (no trash can: a laundry never throws a customer's clothes away - see OrderManager.Return)
    }

    private void BuildFrontStations()
    {
        // two counters side by side: Drop-off (left, its line runs right from its bell) and Pickup (right)
        const float dropW = 7f, pickW = 5f;
        Counter = NewStation<CounterStation>("Counter", RoomManager.Front(-3.6f, -0.5f));
        Counter.Setup("Drop-off", "counter_h", new Vector2(dropW, 1.75f));
        Counter.InitRow(5, 1.25f, dropW);

        PickupCounter = NewStation<CounterStation>("PickupCounter", RoomManager.Front(5.4f, -0.5f));
        PickupCounter.Setup("Pickup", "counter_pickup", new Vector2(pickW, 1.75f));
        PickupCounter.InitRow(5, 0.85f, pickW, true);

        // rails fill the gaps (wall - drop-off - pickup - wall): customers stay in front, staff behind
        var r = RoomManager.FrontBounds;
        float dropL = Counter.transform.position.x - dropW / 2f, dropR = Counter.transform.position.x + dropW / 2f;
        float pickL = PickupCounter.transform.position.x - pickW / 2f, pickR = PickupCounter.transform.position.x + pickW / 2f;
        RailSegment(r.xMin + 0.05f, dropL);
        RailSegment(dropR, pickL);
        RailSegment(pickR, r.xMax - 0.05f);

        // a shelf to park finished clothes, against the right wall: out of the way of the walk from the door to the
        // Pickup counter, so a cloth meant for the counter does not land on it by mistake
        FrontTable = NewTable(RoomManager.Front(8.9f, 2.3f));
    }

    private void RailSegment(float x0, float x1)
    {
        if (x1 - x0 < 0.05f) return;
        // queue posts with a red rope: the boss, staff and customers can't pass, a kid ducks under the rope (NavPath)
        var line = MakeWall(new Vector2((x0 + x1) / 2f, RopeLineY), new Vector2(x1 - x0, 0.35f));
        line.AddComponent<CrawlUnder>();
        RopeRow(x0, x1, line.GetComponent<Collider2D>(), line.GetComponent<CrawlUnder>());
    }

    private const float RopeLineY = -0.6f + RoomManager.FrontDY;
    /// <summary>Width of the street entrance in the bottom wall of the front desk.</summary>
    private const float EntranceGap = 1.5f; // the opening between the entrance door's posts

    /// <summary>Brass posts across [x0, x1] about 1.4 apart, a sagging red rope between each two.</summary>
    private static void RopeRow(float x0, float x1, Collider2D line, CrawlUnder gaps)
    {
        // the end posts stand just beside a counter / wall (post half width 0.25 + a small gap), never overlapping it:
        // a post's feet are behind the counter's front edge, so an overlap looked like it was stuck into the counter
        float a = x0 + 0.3f, b = x1 - 0.3f;
        int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 1.4f));
        float step = (b - a) / n;
        for (int i = 0; i <= n; i++)
        {
            float x = a + i * step;
            // post: feet 0.2 below the line, a solid base wide enough that a kid ducks under the middle of the rope,
            // not brushing past a post
            var post = Deco("QueuePost", "stanchion", new Vector2(x, RopeLineY - 0.2f + 15f / 32f), 2);
            var col = post.gameObject.AddComponent<CircleCollider2D>();
            col.radius = 0.25f;
            col.offset = new Vector2(0f, -0.36f);
            Crowd.RegisterProp(post, col);
            Fx.AddShadow(post.transform, new Vector2(0f, -0.44f), 0.45f, 1);
            if (i == n) break;
            gaps.gaps.Add(x + step / 2f);
            // rope from this post's cap to the next one's, hanging at about a kid's head height
            var rope = Deco("QueueRope", "rope", new Vector2(x + step / 2f, RopeLineY - 0.2f + 11.5f / 16f - 1.5f / 16f), 2);
            rope.transform.localScale = new Vector3(step - 0.25f, 1f, 1f);
            Crowd.RegisterProp(rope, line, 0f, true);
        }
    }

    /// <summary>Tell the pacing model where every step happens.</summary>
    private void RegisterPacing()
    {
        PacingModel.SetCounter(Counter.transform.position);
        PacingModel.SetPickup(PickupCounter.transform.position);
        PacingModel.SetStation(ProcessStep.StainRemoval, FixBench.transform.position);
        PacingModel.SetStation(ProcessStep.MachineWash, WasherB.transform.position);
        PacingModel.SetStation(ProcessStep.HandWash, HandWashPos);
        PacingModel.SetStation(ProcessStep.DryClean, DryCleanerPos);
        PacingModel.SetStation(ProcessStep.MachineDry, Dryer.transform.position);
        PacingModel.SetStation(ProcessStep.AirDry, RackPos);
        PacingModel.SetStation(ProcessStep.Iron, IronPos);
        PacingModel.SetStation(ProcessStep.Fold, FoldTable.transform.position);
        RegisterLanes();
    }

    /// <summary>How many clothes each machine step can run at once (for the time of orders of several).</summary>
    private void RegisterLanes()
    {
        PacingModel.SetLanes(ProcessStep.MachineWash, (WasherA != null ? 1 : 0) + (WasherB != null ? 1 : 0) + (WasherC != null ? 1 : 0));
        PacingModel.SetLanes(ProcessStep.MachineDry, 1);
        PacingModel.SetLanes(ProcessStep.DryClean, 1);
        PacingModel.SetLanes(ProcessStep.AirDry, Rack != null ? Rack.SlotTotal : 1);
    }

    // ---------------- shop purchases ----------------

    public void AddExtraWasher()
    {
        if (WasherC != null) return;
        WasherC = NewMachine("Washer", "washer", MachineKind.Washer, B.washerTime, ExtraWasherSpot);
        RegisterLanes();
        Fx.Burst(ExtraWasherSpot, new Color(0.6f, 0.9f, 1f), 16, 3f);
    }

    public void AddCoffeeCorner()
    {
        var c = Deco("Coffee", "coffee", CoffeeSpot, 3, 1.3f);
        Crowd.RegisterProp(c);
        Fx.AddShadow(c.transform, new Vector2(0f, -0.65f), 1.2f, 2);
        // (no "Free coffee" label: the coffee corner speaks for itself)
        Fx.Burst(CoffeeSpot, new Color(1f, 0.85f, 0.5f), 12, 2f);
    }
}
