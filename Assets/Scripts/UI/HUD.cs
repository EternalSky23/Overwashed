using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// In-game GUI (reworked after the 11/25 feedback):
///  - compact top bar: time, cash, score | phase of the day + workload meter | room + stats
///  - a new order pops up as a ticket in the top-right corner for a few seconds, then slides away
///  - Tab: show / hide the full order list on the right (every order, its steps, where it is, patience)
///  - one line telling you what happens in the OTHER room (machine done, customer waiting, kid...)
///  - banner for rush hours, toasts, pause / result panels. B opens the shop (ShopManager).
/// </summary>
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    /// <summary>Reference pixels (1920x1080) taken by the HUD bands. CameraFit keeps the room inside the rest.</summary>
    public const float TopBand = 104f;
    public const float BottomBand = 54f;
    public const float RightBand = 0f; // the order list overlays the room, so no band is reserved
    private const float TicketWidth = 330f;
    private const float PopupSeconds = 4f;
    public Canvas Canvas { get; private set; }

    public static readonly Color Good = new Color(0.45f, 0.95f, 0.5f);
    public static readonly Color Bad = new Color(1f, 0.42f, 0.38f);
    public static readonly Color Warn = new Color(1f, 0.8f, 0.35f);
    public static readonly Color Info = new Color(0.85f, 0.92f, 1f);

    private static readonly Color PanelColor = new Color(0.12f, 0.1f, 0.17f, 0.92f);
    private static readonly Color TicketColor = new Color(0.98f, 0.96f, 0.89f, 0.97f);
    private static readonly Color HeldFrame = new Color(1f, 0.9f, 0.3f); // the pick marker's yellow
    private const int MaxTickets = 6;

    private Text timeText, cashText, scoreText, phaseText, roomText, statsText, otherRoomText;
    private RectTransform loadFill;
    private Image loadFillImg;
    private Text bannerText;
    private float bannerLife;

    private class Ticket
    {
        public RectTransform Root;
        public Image Bg;
        public Image Frame; // coloured ring: the cloth of this order is in the player's hands
        public Image Icon;
        public Text Title;
        public Text Steps;
        public Text Where;
        public RectTransform TimeFill;
        public Image TimeFillImg;
        public int OrderId = -1;
        public float Shown;   // 0 = off-screen right, 1 = fully visible
        public float Y;
    }
    private readonly List<Ticket> tickets = new List<Ticket>();
    private readonly Dictionary<int, float> popupUntil = new Dictionary<int, float>();
    private bool listOpen;
    private Text ordersHeader;

    private class Toasty
    {
        public Text Text;
        public float Life;
    }
    private RectTransform toastRoot;
    private readonly List<Toasty> toasts = new List<Toasty>();

    private GameBootstrap game;
    private GameObject pausePanel;
    private GameObject resultPanel;
    private Text resultText;
    private bool resultShown;

    public static bool OrdersPanelOpen => Instance != null && Instance.listOpen;

    public static void Toast(string message, Color color)
    {
        if (Instance != null) Instance.AddToast(message, color);
        else Debug.Log("[Toast] " + message);
    }

    /// <summary>Big centred text that fades out (rush hours, room names...).</summary>
    public static void Banner(string text, Color color)
    {
        if (Instance == null) return;
        Instance.bannerText.text = text;
        Instance.bannerText.color = color;
        Instance.bannerLife = 2.4f;
    }

    /// <summary>A new order arrived: its ticket pops up in the top-right corner for a few seconds.</summary>
    public static void NewOrder(Order o)
    {
        if (Instance == null) return;
        Instance.popupUntil[o.Id] = Time.unscaledTime + PopupSeconds;
    }

    public void Build()
    {
        Instance = this;
        var canvas = UIFactory.CreateCanvas("HUD Canvas", 10);
        Canvas = canvas;
        var root = canvas.transform;

        BuildTopBar(root);
        BuildTickets(root);

        otherRoomText = UIFactory.Label(root, "OtherRoom", "", 26, Warn, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -(TopBand - 34)), new Vector2(-TicketWidth - 40, 34)); // just under the top bar, above the room
        otherRoomText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);

        bannerText = UIFactory.Label(root, "Banner", "", 96, Warn, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-RightBand / 2, 160), new Vector2(1400, 140));
        var bo = bannerText.gameObject.AddComponent<Outline>();
        bo.effectColor = new Color(0.1f, 0.05f, 0.1f, 1f);
        bo.effectDistance = new Vector2(4f, -4f);

        // ---- Toasts ----
        toastRoot = UIFactory.Rect(root, "Toasts", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-RightBand / 2, 62), new Vector2(1300, 200));

        // ---- Controls hint ----
        var hintBg = UIFactory.Panel(root, "Controls", new Color(0f, 0f, 0f, 0.6f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 0), new Vector2(0, 46));
        UIFactory.Label(hintBg.transform, "Text",
            "<b>WASD</b> move   <b>Space</b> pick up / put down / swap   <b>E</b> / <b>Click</b> work   <b>Tab</b> orders   <b>B</b> shop   <b>Esc</b> pause   <b>M</b> mute",
            23, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        BuildPausePanel(root);
        BuildResultPanel(root);
    }

    private void BuildTopBar(Transform root)
    {
        var bar = UIFactory.Panel(root, "TopBar", PanelColor, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, TopBand - 34));
        var t = bar.transform;
        timeText = UIFactory.Label(t, "Time", "10:00", 52, Color.white, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(160, 0));
        cashText = UIFactory.Label(t, "Cash", "$0", 38, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(190, 0), new Vector2(190, 0));
        scoreText = UIFactory.Label(t, "Score", "Score 0", 30, Info, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(380, 0), new Vector2(220, 0));

        phaseText = UIFactory.Label(t, "Phase", "", 28, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40, 14), new Vector2(520, 34));
        var loadBg = UIFactory.Panel(t, "LoadBg", new Color(0.05f, 0.05f, 0.08f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-40, -16), new Vector2(380, 14));
        loadFillImg = UIFactory.Panel(loadBg.transform, "Fill", Good, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        loadFill = loadFillImg.rectTransform;

        roomText = UIFactory.Label(t, "Room", "", 30, new Color(1f, 0.92f, 0.55f), TextAnchor.MiddleRight,
            new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-560, 0), new Vector2(300, 0));
        statsText = UIFactory.Label(t, "Stats", "", 24, Color.white, TextAnchor.MiddleRight,
            new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(520, 0));
    }

    private void BuildTickets(Transform root)
    {
        // small tab in the top-right corner: order count + how to open the list
        var tab = UIFactory.Panel(root, "OrdersTab", new Color(0.12f, 0.1f, 0.17f, 0.85f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
            new Vector2(-12, -TopBand + 26), new Vector2(TicketWidth - 24, 40));
        UIFactory.Round(tab);
        ordersHeader = UIFactory.Label(tab.transform, "Text", "", 24, new Color(1f, 0.92f, 0.55f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        for (int i = 0; i < MaxTickets; i++)
        {
            var bg = UIFactory.Panel(root, "Ticket" + i, TicketColor, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-12, 0), new Vector2(TicketWidth - 24, 140));
            UIFactory.Round(bg);
            var tk = new Ticket { Root = bg.rectTransform, Bg = bg };
            tk.Icon = UIFactory.Panel(bg.transform, "Icon", Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(46, 46));
            tk.Icon.preserveAspect = true;
            tk.Title = UIFactory.Label(bg.transform, "Title", "", 24, new Color(0.15f, 0.12f, 0.2f), TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(62, -8), new Vector2(-70, 46));
            tk.Title.GetComponent<Shadow>().enabled = false;
            tk.Steps = UIFactory.Label(bg.transform, "Steps", "", 17, new Color(0.3f, 0.3f, 0.35f), TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(-24, 48));
            tk.Steps.GetComponent<Shadow>().enabled = false;
            tk.Where = UIFactory.Label(bg.transform, "Where", "", 15, new Color(0.35f, 0.38f, 0.5f), TextAnchor.LowerLeft,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(12, 24), new Vector2(-24, 24));
            tk.Where.GetComponent<Shadow>().enabled = false;
            // one line: long places ("Hand Wash (workshop)") shrink instead of wrapping onto the time bar
            tk.Where.resizeTextForBestFit = true;
            tk.Where.resizeTextMinSize = 11;
            tk.Where.resizeTextMaxSize = 15;
            tk.Where.verticalOverflow = VerticalWrapMode.Truncate; // best fit only works when the text may not overflow
            var timeBg = UIFactory.Panel(bg.transform, "TimeBg", new Color(0.2f, 0.2f, 0.25f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(12, 10), new Vector2(-24, 12));
            tk.TimeFillImg = UIFactory.Panel(timeBg.transform, "Fill", Good, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            tk.TimeFill = tk.TimeFillImg.rectTransform;
            // corner brackets like the in-world pick marker: drawn last (over the icon and the bar), on the card's own
            // edge (the cards sit close to the screen edge), thin and fixed-size so they fit the compact pop-up too
            tk.Frame = UIFactory.Panel(bg.transform, "Frame", HeldFrame, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f));
            tk.Frame.sprite = PixelArt.Get("ui_select_frame");
            tk.Frame.type = Image.Type.Sliced;
            tk.Frame.pixelsPerUnitMultiplier = 2.6f;
            tk.Frame.fillCenter = false;
            tk.Frame.enabled = false;
            bg.gameObject.SetActive(false);
            tickets.Add(tk);
        }
    }

    private void BuildPausePanel(Transform root)
    {
        var dim = UIFactory.Stretch(root, "PausePanel", new Color(0f, 0f, 0f, 0.7f), true);
        pausePanel = dim.gameObject;
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.16f, 0.13f, 0.22f, 0.98f), new Vector2(0, 20), new Vector2(1100, 620));
        UIFactory.Label(box.transform, "Title", "PAUSED", 80, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(800, 110));
        UIFactory.Label(box.transform, "Recipes", RecipeText(), 28, Info, TextAnchor.UpperLeft,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(900, 250));
        UIFactory.Button(box.transform, "Resume", new Vector2(-340, -220), new Vector2(300, 84), new Color(0.25f, 0.6f, 0.35f), TogglePause);
        // game is already paused here, so the tutorial must not touch the time scale
        UIFactory.Button(box.transform, "Tutorial", new Vector2(0, -220), new Vector2(300, 84), new Color(0.3f, 0.45f, 0.7f), () => TutorialPanel.Open(false));
        UIFactory.Button(box.transform, "Main Menu", new Vector2(340, -220), new Vector2(300, 84), new Color(0.6f, 0.32f, 0.32f), GoToMenu);
        pausePanel.SetActive(false);
    }

    private void BuildResultPanel(Transform root)
    {
        var dim = UIFactory.Stretch(root, "ResultPanel", new Color(0.05f, 0.04f, 0.08f, 0.85f), true);
        resultPanel = dim.gameObject;
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.16f, 0.13f, 0.22f, 0.98f), new Vector2(0, 10), new Vector2(1100, 860));
        UIFactory.Label(box.transform, "Title", "CLOSING TIME!", 90, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(1000, 130));
        resultText = UIFactory.Label(box.transform, "Result", "", 36, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 520));
        UIFactory.Button(box.transform, "Play Again", new Vector2(-190, -340), new Vector2(340, 90), new Color(0.25f, 0.6f, 0.35f), Restart);
        UIFactory.Button(box.transform, "Main Menu", new Vector2(190, -340), new Vector2(340, 90), new Color(0.6f, 0.32f, 0.32f), GoToMenu);
        resultPanel.SetActive(false);
    }

    public static string RecipeText()
    {
        return "<b>Recipes</b>  (stained clothes: Stain Remover first!)\n" +
               "T-shirt :  Washer → Dryer → Fold\n" +
               "Shirt   :  Washer → Drying Rack → Iron → Fold\n" +
               "Sweater :  Hand Wash → Drying Rack → Fold\n" +
               "Suit    :  Dry Cleaner → Iron → Fold\n" +
               "<color=#FFCC60>Mistake = -1★ + defect → Repair Bench, then continue.</color>";
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        timeText.text = gm.GetShopClock(); // the shop's time of day (the wall clocks show the same)
        timeText.color = gm.GameTime < 30f && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? Bad : Color.white;
        cashText.text = $"$ {gm.Cash}";
        scoreText.text = $"Score {gm.Score}";
        statsText.text = $"Delivered <color=#7CF080>{gm.ClothesDelivered}</color>   Ruined <color=#FF7A70>{gm.ClothesRuined}</color>   Left <color=#FFCC60>{gm.CustomersLost}</color>";

        UpdatePhase();
        UpdateRoomInfo();
        UpdateTickets();
        UpdateToasts();
        UpdateBanner();

        bool blocked = resultShown || TutorialPanel.IsOpen || ShopManager.IsOpen || ShopManager.ClosedFrame == Time.frameCount;
        if (Input.GetKeyDown(KeyCode.Tab) && !blocked) ToggleOrdersPanel();
        // Esc closes the tutorial / shop first (they handle the key themselves)
        if (Input.GetKeyDown(KeyCode.Escape) && !blocked) TogglePause();

        // last 30 seconds: switch to the hurry-up music
        if (gm.IsRunning && gm.GameTime <= 30f) AudioManager.PlayBgm(AudioManager.Bgm.Hurry);

        if (gm.IsTimeOver && !resultShown) ShowResult();
    }

    /// <summary>Tab: show / hide the full order list.</summary>
    public void ToggleOrdersPanel() => listOpen = !listOpen;

    private void UpdatePhase()
    {
        var om = OrderManager.Instance;
        if (om == null || om.Phase == null) { phaseText.text = ""; return; }
        bool rush = PacingModel.IsRush(om.Phase);
        phaseText.text = $"{(rush ? "<color=#FFB050>" : "")}{om.Phase.name}{(rush ? "</color>" : "")}  <size=20>workload</size>";
        float l = Mathf.Clamp01(om.Load);
        loadFill.anchorMax = new Vector2(l, 1f);
        loadFillImg.color = l < 0.6f ? Good : l < 0.9f ? Warn : Bad;
    }

    private void UpdateRoomInfo()
    {
        var rm = RoomManager.Instance;
        if (rm == null) return;
        roomText.text = RoomManager.NameOf(rm.Current);
        otherRoomText.text = OtherRoomNews(rm.Current);
    }

    /// <summary>What needs attention in the room you are NOT in.</summary>
    private string OtherRoomNews(Room current)
    {
        var parts = new List<string>();
        if (game == null) game = FindObjectOfType<GameBootstrap>();
        if (game == null) return "";
        if (current == Room.Front)
        {
            int done = 0, jams = 0;
            foreach (var s in game.Stations)
            {
                if (s is MachineStation m) { if (m.HasFinishedCloth) done++; if (m.IsJammed) jams++; }
            }
            if (done > 0) parts.Add($"{done} machine{(done > 1 ? "s" : "")} finished");
            if (jams > 0) parts.Add("a machine is jammed");
            if (PuddleStation.Count > 0) parts.Add("soap spill");
            if (parts.Count == 0) return "";
            return "WORKSHOP: " + string.Join("  ·  ", parts);
        }
        var om = OrderManager.Instance;
        int ready = 0, waitingDrop = 0, late = 0;
        if (om != null)
        {
            foreach (var o in om.ActiveOrders)
            {
                if (o.Queued) waitingDrop++;
                else if (o.Late) late++;
            }
        }
        foreach (var c in game.Counter.ClothesHere()) if (!c.AwaitingPickup) ready++;
        if (waitingDrop > 0) parts.Add($"<color=#FFE070>{waitingDrop} in line to drop off</color>");
        if (late > 0) parts.Add($"<color=#FF7A70>{late} at Pickup, waiting for their clothes</color>");
        if (ready > 0) parts.Add($"{ready} cloth{(ready > 1 ? "es" : "")} on the Drop-off counter");
        if (Kid.AnyIn(Room.Front)) parts.Add("<color=#FF7A70>KID at the front desk!</color>");
        if (parts.Count == 0) return "";
        return "FRONT DESK: " + string.Join("  ·  ", parts);
    }

    private void UpdateTickets()
    {
        var orders = OrderManager.Instance != null ? OrderManager.Instance.ActiveOrders : new List<Order>();
        float now = Time.unscaledTime;

        int count = 0;
        foreach (var o in orders) if (o.Cloth != null && !o.Queued) count++;
        ordersHeader.text = listOpen
            ? $"ORDERS ({count})   <size=19>[Tab] hide list</size>"
            : $"ORDERS ({count})   <size=19>[Tab] show list</size>";

        // which orders get a ticket: all of them while the list is open, otherwise only fresh pop-ups
        var visible = new List<Order>();
        foreach (var o in orders)
        {
            if (o.Cloth == null || o.Queued) continue; // no ticket until the order is taken at the counter
            bool popup = popupUntil.TryGetValue(o.Id, out float until) && until > now;
            if (listOpen || popup) visible.Add(o);
        }

        // free tickets whose order is gone or hidden (they slide out first)
        foreach (var tk in tickets)
        {
            bool keep = false;
            foreach (var o in visible) if (o.Id == tk.OrderId) keep = true;
            if (!keep && tk.OrderId >= 0)
            {
                tk.Shown = Mathf.MoveTowards(tk.Shown, 0f, Time.unscaledDeltaTime * 3.5f);
                PlaceTicket(tk);
                if (tk.Shown <= 0f) { tk.OrderId = -1; tk.Bg.gameObject.SetActive(false); }
            }
        }

        float y = -TopBand - 22f;
        foreach (var o in visible)
        {
            var tk = TicketFor(o);
            if (tk == null) continue;
            if (!tk.Bg.gameObject.activeSelf) tk.Bg.gameObject.SetActive(true);
            tk.Y = tk.Shown <= 0f ? y : Mathf.Lerp(tk.Y, y, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f));
            tk.Shown = Mathf.MoveTowards(tk.Shown, 1f, Time.unscaledDeltaTime * 3.5f);
            // pop-ups are compact (name, price, patience); the open list shows every detail
            SetCompact(tk, !listOpen);
            PlaceTicket(tk);
            y -= (listOpen ? 140f : 76f) + 8f;
            FillTicket(tk, o);
        }
    }

    private static void SetCompact(Ticket tk, bool compact)
    {
        tk.Root.sizeDelta = new Vector2(TicketWidth - 24, compact ? 76f : 140f);
        tk.Steps.enabled = tk.Where.enabled = !compact;
    }

    private Ticket TicketFor(Order o)
    {
        foreach (var tk in tickets) if (tk.OrderId == o.Id) return tk;
        foreach (var tk in tickets)
            if (tk.OrderId < 0) { tk.OrderId = o.Id; tk.Shown = 0f; return tk; }
        return null;
    }

    private static void PlaceTicket(Ticket tk)
    {
        float e = 1f - tk.Shown;
        tk.Root.anchoredPosition = new Vector2(-12 + e * e * (TicketWidth + 20), tk.Y);
    }

    private static void FillTicket(Ticket tk, Order o)
    {
        var cloth = o.Cloth;
        tk.Icon.sprite = PixelArt.Get(PixelArt.ClothKey(cloth.Type));
        string stars = cloth.Stars < ClothBase.MaxStars ? $" <color=#D08A20>{new string('★', cloth.Stars)}{new string('☆', ClothBase.MaxStars - cloth.Stars)}</color>" : "";
        string vip = o.Vip ? "<color=#C8A000><b>VIP </b></color>" : "";
        int pay = OrderManager.Payout(o, cloth, out _);
        tk.Title.text = $"{vip}<b>{cloth.DisplayName}</b>  <size=20>${pay}</size>{stars}";
        tk.Steps.text = StepsText(cloth);
        tk.Where.text = "@ " + WhereIs(o) + (o.Late ? "  <color=#D04030><b>CUSTOMER WAITING!</b></color>" : $"  <color=#6A7080>back in {Mathf.CeilToInt(o.TimeLeft)}s</color>");

        // the bar: time until the customer comes back; once they are back, how long they still wait
        float t = o.Late ? Mathf.Clamp01(o.TimeLeft / GameData.Balance.pickupWait) : Mathf.Clamp01(o.TimeLeft / o.TotalTime);
        tk.TimeFill.anchorMax = new Vector2(t, 1f);
        tk.TimeFillImg.color = o.Late ? Bad : t > 0.5f ? Good : t > 0.25f ? Warn : Bad;
        bool urgent = (o.Late || t < 0.25f) && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
        tk.Bg.color = urgent ? new Color(1f, 0.8f, 0.75f, 0.97f) : o.Vip ? new Color(1f, 0.95f, 0.75f, 0.97f) : TicketColor;
        // the cloth in the player's hands: its card is framed with corner brackets, like a picked cloth in the world
        bool held = PlayerController.Instance != null && PlayerController.Instance.Held == (IHoldable)cloth;
        tk.Frame.enabled = held;
        if (held) tk.Frame.rectTransform.localScale = Vector3.one * (1f + 0.015f * Mathf.Sin(Time.unscaledTime * 7f));
    }

    private static string StepsText(ClothBase cloth)
    {
        var sb = new StringBuilder();
        if (cloth.ReturnBagged) return "<color=#B0702A><b>BAGGED TO RETURN</b></color> → <b>Pickup</b>";
        if (cloth.NeedsRepair) return $"<color=#C04020><b>{ClothBase.DefectName(cloth.CurrentDefect)}!</b></color> → <b>Repair Bench</b>";
        if (cloth.IsBroken) return "<color=#C04020><b>RUINED</b></color> → bag it at <b>Pack</b>";
        if (cloth.IsStained) sb.Append("<color=#B0702A><b>STAIN!</b></color> → ");
        var proc = cloth.GetProcedure();
        for (int i = 0; i < proc.Length; i++)
        {
            if (i > 0) sb.Append(" → ");
            string name = ProcessStepUtil.ShortName(proc[i]);
            if (i < cloth.StepIndex) sb.Append($"<color=#3A9A4A>✓{name}</color>");
            else if (i == cloth.StepIndex && !cloth.IsStained) sb.Append($"<color=#C04020><b>{name}</b></color>");
            else sb.Append($"<color=#8A8A95>{name}</color>");
        }
        if (cloth.IsFinished) return "<color=#3A9A4A><b>PACKED - bring it to the Pickup counter!</b></color>";
        return sb.ToString();
    }

    /// <summary>Where a cloth is right now (order management panel).</summary>
    private static string WhereIs(Order o)
    {
        var c = o.Cloth;
        if (c == null) return "-";
        if (o.Customer != null && c.transform.parent == o.Customer.transform) return "customer in line";
        if (PlayerController.Instance != null && PlayerController.Instance.Held == (IHoldable)c) return "<color=#2E8A3E><b>in your hands</b></color>";
        if (c.CurrentStation != null) return $"{c.CurrentStation.Title} ({(c.CurrentStation.Room == Room.Front ? "front" : "workshop")})";
        if (c.GetComponentInParent<Assistant>() != null) return "carried by the runner";
        return "?";
    }

    private void UpdateBanner()
    {
        if (bannerLife <= 0f) { bannerText.text = ""; return; }
        bannerLife -= Time.unscaledDeltaTime;
        var c = bannerText.color;
        c.a = Mathf.Clamp01(bannerLife / 0.6f);
        bannerText.color = c;
        float s = 1f + Mathf.Max(0f, bannerLife - 2f) * 0.6f;
        bannerText.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    private void AddToast(string message, Color color)
    {
        var t = UIFactory.Label(toastRoot, "Toast", message, 30, color, TextAnchor.MiddleCenter,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 40));
        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        toasts.Insert(0, new Toasty { Text = t, Life = 3.2f });
        UpdateToasts();
        while (toasts.Count > 4)
        {
            Destroy(toasts[toasts.Count - 1].Text.gameObject);
            toasts.RemoveAt(toasts.Count - 1);
        }
    }

    private void UpdateToasts()
    {
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            var t = toasts[i];
            t.Life -= Time.unscaledDeltaTime;
            if (t.Life <= 0f)
            {
                Destroy(t.Text.gameObject);
                toasts.RemoveAt(i);
                continue;
            }
            var c = t.Text.color;
            c.a = Mathf.Clamp01(t.Life / 0.6f);
            t.Text.color = c;
        }
        for (int i = 0; i < toasts.Count; i++)
        {
            toasts[i].Text.rectTransform.anchoredPosition = new Vector2(0, i * 42);
        }
    }

    private void TogglePause()
    {
        bool paused = !pausePanel.activeSelf;
        pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    private void ShowResult()
    {
        resultShown = true;
        AudioManager.StopBgm();
        AudioManager.Play(AudioManager.Sfx.TimeUp, 1f, 3f);
        var gm = GameManager.Instance;
        gm.StopGame();
        Time.timeScale = 1f;
        pausePanel.SetActive(false);
        listOpen = false;
        resultPanel.SetActive(true);
        var om = OrderManager.Instance;
        float ratio = om != null ? om.AverageLeadRatio() : 0f;
        string pace = ratio > 0f ? $"Average order took <b>{ratio:0.0}x</b> the ideal time  (pace x{om.Pace:0.00})\n" : "";
        resultText.text =
            $"Clothes delivered:  <color=#7CF080>{gm.ClothesDelivered}</color>   (late: {gm.LateDeliveries})\n" +
            $"Repairs made:  <color=#C8A0FF>{gm.Repairs}</color>     Clothes ruined:  <color=#FF7A70>{gm.ClothesRuined}</color>\n" +
            $"Handed back unfinished:  <color=#FFCC60>{gm.ClothesReturned}</color>     gave up in line:  <color=#FFCC60>{gm.CustomersLost}</color>\n" +
            $"Money spent in the shop / on staff:  ${gm.MoneySpent}\n" +
            $"<size=28><color=#AFC0D8>{pace}</color></size>\n" +
            $"Cash:  <color=#FFE066>${gm.Cash}</color>\n" +
            $"<size=60><b>Score: {gm.Score}</b></size>";
    }

    private void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void GoToMenu()
    {
        Time.timeScale = 1f;
        if (GameManager.Instance != null) GameManager.Instance.StopGame();
        SceneManager.LoadScene("Menu");
    }
}
