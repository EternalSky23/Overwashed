using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// In-game GUI (reworked after the 11/25 feedback):
///  - compact top bar: time, cash, score | phase of the day + workload meter | room + stats
///  - order tickets in a column on the RIGHT; new orders pop in from the side
///  - Tab: order management panel (every order, where its cloth is, stars, time, pay)
///  - one line telling you what happens in the OTHER room (machine done, customer waiting, kid...)
///  - banner for rush hours, toasts, pause / result panels. B opens the shop (ShopManager).
/// </summary>
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    /// <summary>Reference pixels (1920x1080) taken by the HUD bands. CameraFit keeps the room inside the rest.</summary>
    public const float TopBand = 104f;
    public const float BottomBand = 54f;
    public const float RightBand = 330f;
    public Canvas Canvas { get; private set; }

    public static readonly Color Good = new Color(0.45f, 0.95f, 0.5f);
    public static readonly Color Bad = new Color(1f, 0.42f, 0.38f);
    public static readonly Color Warn = new Color(1f, 0.8f, 0.35f);
    public static readonly Color Info = new Color(0.85f, 0.92f, 1f);

    private static readonly Color PanelColor = new Color(0.12f, 0.1f, 0.17f, 0.92f);
    private static readonly Color TicketColor = new Color(0.98f, 0.96f, 0.89f, 0.97f);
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
        public Image Icon;
        public Text Title;
        public Text Steps;
        public RectTransform TimeFill;
        public Image TimeFillImg;
        public int OrderId = -1;
        public float SlideIn;
    }
    private readonly List<Ticket> tickets = new List<Ticket>();

    private class Toasty
    {
        public Text Text;
        public float Life;
    }
    private RectTransform toastRoot;
    private readonly List<Toasty> toasts = new List<Toasty>();

    private GameObject ordersPanel;
    private readonly Text[] orderColumns = new Text[7];
    private Text ordersFooter;
    private GameBootstrap game;
    private GameObject pausePanel;
    private GameObject resultPanel;
    private Text resultText;
    private bool resultShown;

    public static bool OrdersPanelOpen => Instance != null && Instance.ordersPanel != null && Instance.ordersPanel.activeSelf;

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

    /// <summary>A new order arrived: its ticket slides in from the right.</summary>
    public static void NewOrder(Order o)
    {
        Toast($"New {(o.Vip ? "VIP " : "")}customer: {o.Cloth.DisplayName}{(o.Stained ? " (stained)" : "")}", o.Vip ? Warn : Info);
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
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(20, -TopBand + 2), new Vector2(-RightBand - 40, 34));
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

        BuildOrdersPanel(root);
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
        var header = UIFactory.Label(root, "OrdersHeader", "ORDERS  <size=20>(Tab: details)</size>", 26, new Color(1f, 0.92f, 0.55f), TextAnchor.MiddleLeft,
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -TopBand + 30), new Vector2(RightBand - 20, 36));
        header.gameObject.AddComponent<Outline>().effectColor = Color.black;
        for (int i = 0; i < MaxTickets; i++)
        {
            var bg = UIFactory.Panel(root, "Ticket" + i, TicketColor, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-12, 0), new Vector2(RightBand - 24, 128));
            UIFactory.Round(bg);
            var tk = new Ticket { Root = bg.rectTransform, Bg = bg };
            tk.Icon = UIFactory.Panel(bg.transform, "Icon", Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(46, 46));
            tk.Icon.preserveAspect = true;
            tk.Title = UIFactory.Label(bg.transform, "Title", "", 24, new Color(0.15f, 0.12f, 0.2f), TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(62, -8), new Vector2(-70, 46));
            tk.Title.GetComponent<Shadow>().enabled = false;
            tk.Steps = UIFactory.Label(bg.transform, "Steps", "", 19, new Color(0.3f, 0.3f, 0.35f), TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(-24, 48));
            tk.Steps.GetComponent<Shadow>().enabled = false;
            var timeBg = UIFactory.Panel(bg.transform, "TimeBg", new Color(0.2f, 0.2f, 0.25f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(12, 10), new Vector2(-24, 12));
            tk.TimeFillImg = UIFactory.Panel(timeBg.transform, "Fill", Good, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            tk.TimeFill = tk.TimeFillImg.rectTransform;
            bg.gameObject.SetActive(false);
            tickets.Add(tk);
        }
    }

    private void BuildOrdersPanel(Transform root)
    {
        var box = UIFactory.Card(root, "OrdersPanel", new Color(0.1f, 0.08f, 0.15f, 0.95f), new Vector2(-RightBand / 2, 0), new Vector2(1300, 720), false);
        ordersPanel = box.gameObject;
        UIFactory.Label(box.transform, "Title", "ORDER MANAGEMENT  <size=24>(Tab to close - the game keeps running)</size>", 40, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(36, -16), new Vector2(-72, 60));
        for (int i = 0; i < ColumnNames.Length; i++)
        {
            orderColumns[i] = UIFactory.Label(box.transform, "Col" + i, "", 26, Color.white, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40 + ColumnX[i], -96), new Vector2(i == 3 ? 370 : 240, 480));
            orderColumns[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            orderColumns[i].lineSpacing = 1.25f;
        }
        ordersFooter = UIFactory.Label(box.transform, "Footer", "", 26, new Color(0.69f, 0.75f, 0.85f), TextAnchor.LowerLeft,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(40, 24), new Vector2(-80, 110));
        ordersPanel.SetActive(false);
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

        timeText.text = gm.GetRemainingTime();
        timeText.color = gm.GameTime < 30f && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? Bad : Color.white;
        cashText.text = $"$ {gm.Cash}";
        scoreText.text = $"Score {gm.Score}";
        statsText.text = $"Delivered <color=#7CF080>{gm.ClothesDelivered}</color>   Ruined <color=#FF7A70>{gm.ClothesRuined}</color>   Left <color=#FFCC60>{gm.OrdersExpired}</color>";

        UpdatePhase();
        UpdateRoomInfo();
        UpdateTickets();
        UpdateToasts();
        UpdateBanner();
        if (ordersPanel.activeSelf) FillOrdersPanel();

        bool blocked = resultShown || TutorialPanel.IsOpen || ShopManager.IsOpen || ShopManager.ClosedFrame == Time.frameCount;
        if (Input.GetKeyDown(KeyCode.Tab) && !blocked) ordersPanel.SetActive(!ordersPanel.activeSelf);
        // Esc closes the tutorial / shop first (they handle the key themselves)
        if (Input.GetKeyDown(KeyCode.Escape) && !blocked)
        {
            if (ordersPanel.activeSelf) ordersPanel.SetActive(false);
            else TogglePause();
        }

        // last 30 seconds: switch to the hurry-up music
        if (gm.IsRunning && gm.GameTime <= 30f) AudioManager.PlayBgm(AudioManager.Bgm.Hurry);

        if (gm.IsTimeOver && !resultShown) ShowResult();
    }

    public void ToggleOrdersPanel()
    {
        ordersPanel.SetActive(!ordersPanel.activeSelf);
        toastRoot.gameObject.SetActive(!ordersPanel.activeSelf); // toasts would print over the table
    }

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
                if (o.Cloth != null && o.Customer != null && o.Cloth.transform.parent == o.Customer.transform) waitingDrop++;
                if (o.Late) late++;
            }
        }
        foreach (var c in game.Counter.ClothesHere()) ready++;
        if (ready > 0) parts.Add($"{ready} cloth{(ready > 1 ? "es" : "")} on the counter");
        if (waitingDrop > 0) parts.Add($"{waitingDrop} customer{(waitingDrop > 1 ? "s" : "")} waiting to drop off");
        if (late > 0) parts.Add($"<color=#FF7A70>{late} angry customer{(late > 1 ? "s" : "")}</color>");
        if (Kid.FindNear(RoomManager.FrontBounds.center, 30f) != null) parts.Add("<color=#FF7A70>KID at the front desk!</color>");
        if (parts.Count == 0) return "";
        return "FRONT DESK: " + string.Join("  ·  ", parts);
    }

    private void UpdateTickets()
    {
        var orders = OrderManager.Instance != null ? OrderManager.Instance.ActiveOrders : null;
        float y = -TopBand - 6f;
        for (int i = 0; i < tickets.Count; i++)
        {
            var tk = tickets[i];
            if (orders == null || i >= orders.Count || orders[i].Cloth == null)
            {
                if (tk.Bg.gameObject.activeSelf) tk.Bg.gameObject.SetActive(false);
                tk.OrderId = -1;
                continue;
            }
            var o = orders[i];
            var cloth = o.Cloth;
            if (!tk.Bg.gameObject.activeSelf) tk.Bg.gameObject.SetActive(true);
            if (tk.OrderId != o.Id)
            {
                // a brand-new order pops in from the right (tickets that only move up do not)
                var gm = GameManager.Instance;
                if (gm != null && gm.Elapsed - o.SpawnTime < 0.5f) tk.SlideIn = 1f;
                tk.OrderId = o.Id;
            }
            tk.SlideIn = Mathf.MoveTowards(tk.SlideIn, 0f, Time.unscaledDeltaTime * 3.5f);
            float ease = tk.SlideIn * tk.SlideIn;
            tk.Root.anchoredPosition = new Vector2(-12 + ease * (RightBand + 20), y);
            y -= 136f;

            tk.Icon.sprite = PixelArt.Get(PixelArt.ClothKey(cloth.Type));
            string stars = cloth.Stars < ClothBase.MaxStars ? $" <color=#D08A20>{new string('★', cloth.Stars)}{new string('☆', ClothBase.MaxStars - cloth.Stars)}</color>" : "";
            string vip = o.Vip ? "<color=#C8A000><b>VIP </b></color>" : "";
            int pay = OrderManager.Payout(o, cloth, out _);
            tk.Title.text = $"{vip}<b>{cloth.DisplayName}</b>  <size=20>${pay}</size>{stars}";
            tk.Steps.text = StepsText(cloth);

            float t = o.Late ? Mathf.Clamp01(o.TimeLeft / (o.TotalTime * GameData.Balance.lateGraceFraction)) : Mathf.Clamp01(o.TimeLeft / o.TotalTime);
            tk.TimeFill.anchorMax = new Vector2(t, 1f);
            tk.TimeFillImg.color = o.Late ? Bad : t > 0.5f ? Good : t > 0.25f ? Warn : Bad;
            bool urgent = (o.Late || t < 0.25f) && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
            tk.Bg.color = urgent ? new Color(1f, 0.8f, 0.75f, 0.97f) : o.Vip ? new Color(1f, 0.95f, 0.75f, 0.97f) : TicketColor;
        }
    }

    private static string StepsText(ClothBase cloth)
    {
        var sb = new StringBuilder();
        if (cloth.NeedsRepair) return $"<color=#C04020><b>{ClothBase.DefectName(cloth.CurrentDefect)}!</b></color> → <b>Repair Bench</b>";
        if (cloth.IsBroken) return "<color=#C04020><b>RUINED</b></color> - throw it away";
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
        if (cloth.IsFinished) return "<color=#3A9A4A><b>READY - bring it to the counter!</b></color>";
        return sb.ToString();
    }

    /// <summary>Where a cloth is right now (order management panel).</summary>
    private static string WhereIs(Order o)
    {
        var c = o.Cloth;
        if (c == null) return "-";
        if (o.Customer != null && c.transform.parent == o.Customer.transform) return "customer walking in";
        if (PlayerController.Instance != null && PlayerController.Instance.Held == (IHoldable)c) return "<color=#7CF080>in your hands</color>";
        if (c.CurrentStation != null) return $"{c.CurrentStation.Title} ({(c.CurrentStation.Room == Room.Front ? "front" : "workshop")})";
        if (c.GetComponentInParent<Assistant>() != null) return "carried by the runner";
        return "?";
    }

    private static readonly string[] ColumnNames = { "#", "Cloth", "Next step", "Where is it", "Patience", "Quality", "Pay" };
    private static readonly float[] ColumnX = { 0, 60, 300, 500, 880, 1060, 1170 };

    private void FillOrdersPanel()
    {
        var om = OrderManager.Instance;
        if (om == null) return;
        var cols = new StringBuilder[ColumnNames.Length];
        for (int i = 0; i < cols.Length; i++) cols[i] = new StringBuilder($"<b><color=#FFE066>{ColumnNames[i]}</color></b>\n");
        foreach (var o in om.ActiveOrders)
        {
            var c = o.Cloth;
            if (c == null) continue;
            string next = c.NeedsRepair ? "<color=#FF7A70>Repair Bench</color>" : c.IsBroken ? "<color=#FF7A70>Trash</color>" : c.IsFinished ? "<color=#7CF080>Counter</color>" :
                c.NextStep.HasValue ? ProcessStepUtil.ShortName(c.NextStep.Value) : "-";
            cols[0].AppendLine(o.Id.ToString());
            cols[1].AppendLine((o.Vip ? "<color=#FFD040>VIP</color> " : "") + c.DisplayName + (c.IsStained ? " <color=#C08040>(stain)</color>" : ""));
            cols[2].AppendLine(next);
            cols[3].AppendLine(WhereIs(o));
            cols[4].AppendLine(o.Late ? $"<color=#FF7A70>LATE {o.TimeLeft:0}s</color>" : $"{o.TimeLeft:0}s / {o.TotalTime:0}s");
            cols[5].AppendLine(new string('★', c.Stars) + new string('☆', ClothBase.MaxStars - c.Stars));
            cols[6].AppendLine("$" + OrderManager.Payout(o, c, out _));
        }
        if (om.ActiveOrders.Count == 0) cols[1].AppendLine("No open orders - customers will come in soon.");
        for (int i = 0; i < cols.Length; i++) orderColumns[i].text = cols[i].ToString();

        var ph = om.Phase;
        ordersFooter.text = $"Phase: <b>{(ph != null ? ph.name : "-")}</b>    workload {om.Load * 100:0}%    your pace x{om.Pace:0.00}    queued work {om.Backlog:0}s\n" +
                            "<size=22>Customers only come in when you have time for them, and each one's patience is computed from the expected time of THAT cloth " +
                            "(lead time × 1.7 + 20 s). See docs/Balancing.md.</size>";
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
        outline.effectDistance = new Vector2(2.5f, -2.5f);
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
        ordersPanel.SetActive(false);
        resultPanel.SetActive(true);
        var om = OrderManager.Instance;
        float ratio = om != null ? om.AverageLeadRatio() : 0f;
        string pace = ratio > 0f ? $"Average order took <b>{ratio:0.0}x</b> the ideal time  (pace x{om.Pace:0.00})\n" : "";
        resultText.text =
            $"Clothes delivered:  <color=#7CF080>{gm.ClothesDelivered}</color>   (late: {gm.LateDeliveries})\n" +
            $"Repairs made:  <color=#C8A0FF>{gm.Repairs}</color>     Clothes ruined:  <color=#FF7A70>{gm.ClothesRuined}</color>\n" +
            $"Customers who left:  <color=#FFCC60>{gm.OrdersExpired}</color>\n" +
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
