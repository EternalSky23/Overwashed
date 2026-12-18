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
    public const float PopupSeconds = 4f; // a new order (or random event) card shows this long, then folds away until Tab
    public Canvas Canvas { get; private set; }

    public static readonly Color Good = new Color(0.45f, 0.95f, 0.5f);
    public static readonly Color Bad = new Color(1f, 0.42f, 0.38f);
    public static readonly Color Warn = new Color(1f, 0.8f, 0.35f);
    public static readonly Color Info = new Color(0.85f, 0.92f, 1f);

    private static readonly Color PanelColor = new Color32(20, 31, 48, 248);
    private static readonly Color TicketColor = new Color(0.98f, 0.96f, 0.89f, 0.97f);
    private static readonly Color HeldFrame = new Color(1f, 0.9f, 0.3f); // the pick marker's yellow
    private const int MaxTickets = 6;

    private Text timeText, cashText, scoreText, phaseText, roomText, statsText, otherRoomText, streakText;
    private RectTransform streakRect;
    private Vector2 streakHome;
    private int shownStreak, lostStreak;
    private float lostAt = -10f, streakPopAt = -10f;
    private OrderManager streakSource;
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
        public readonly Image[] Pile = new Image[3]; // an order of 2-3 clothes: all of them, overlapped in the icon's square
        public Text Title;
        public Text Steps;
        public RectTransform StepRow;                          // the steps as station pictures
        public readonly List<StepSlot> StepIcons = new List<StepSlot>();
        public Text Where;
        public RectTransform TimeFill;
        public Image TimeFillImg;
        public int OrderId = -1;
        public float Shown;   // 0 = off-screen right, 1 = fully visible
        public float Y;
    }
    private readonly List<Ticket> tickets = new List<Ticket>();

    // one picture in a card's step row: the station (or the cloth), a tick when done, a bar under the current one
    private class StepSlot { public Image Icon; public Text Tick; public Image Arrow; }
    private enum StepState { Done, Now, Later, Alert, Plain }
    private struct StepIcon
    {
        public string Key; public StepState State; public bool Gap; public int Row;
        public StepIcon(string key, StepState state, bool gap = false, int row = 0) { Key = key; State = state; Gap = gap; Row = row; }
    }
    private static readonly List<StepIcon> stepBuf = new List<StepIcon>();
    private static readonly List<StepIcon> rowBuf = new List<StepIcon>();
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
    private LaundryEventHUD laundryEvents;
    private GameObject pausePanel;
    private GameObject resultPanel;
    private Text resultTitle;
    private Image[] resultStars;
    private Button retryButton, menuButton, nextButton;
    private Text resultText;
    private bool resultShown;
    private bool introShown;
    private int lastStrikes;

    /// <summary>Top bar: "DAY 2 ★★☆" and what the next star needs.</summary>
    private static string DayLine(GameManager gm)
    {
        var day = GameData.Day;
        if (day == null) return $"Score {gm.Score}";
        if (day.endless)
        {
            // strikes as crosses: red = used, grey = left
            int used = Mathf.Min(gm.Strikes, gm.StrikeLimit);
            string marks = $"<color=#FF6A5A>{new string('✖', used)}</color><color=#5A5670>{new string('✖', gm.StrikeLimit - used)}</color>";
            int bestMoney = DayProgress.BestMoney(GameData.DayCount);
            string best = DayProgress.HasBest(GameData.DayCount) ? $"best ${bestMoney}" : "no best yet";
            return $"<size=26><b>ENDLESS</b> {marks}</size>\n<size=17>earned ${gm.EarnedToday}  ·  {best}</size>";
        }
        int stars = gm.StarsNow;
        int next = day.NextStarAt(gm.EarnedToday);
        string starRow = $"<color=#FFD040>{new string('★', stars)}</color><color=#5A5670>{new string('★', 3 - stars)}</color>";
        string goal = next > 0 ? $"next ★ at ${next}" : "<color=#FFD040>3 stars!</color>";
        return $"<size=26><b>DAY {GameData.DayIndex + 1}</b> {starRow}</size>\n<size=17>today ${gm.EarnedToday}  ·  {goal}</size>";
    }

    /// <summary>When the day starts (after the tutorial): its name big, what is new in a toast.</summary>
    private void ShowDayIntro()
    {
        introShown = true;
        var day = GameData.Day;
        if (day == null) return;
        Banner(day.endless ? "ENDLESS MODE" : $"DAY {GameData.DayIndex + 1}: {day.title}", new Color(1f, 0.9f, 0.45f));
        bannerLife = 3.2f;
        if (!string.IsNullOrEmpty(day.intro)) Toast(day.intro.Replace("\n", "  "), Info);
        if (!string.IsNullOrEmpty(day.watchOut))
            foreach (var line in day.watchOut.Split('\n')) Toast("NEW: " + line, Warn);
        if (day.endless) return;
        Toast($"Stars today: ★ ${day.OneStar}   ★★ ${day.TwoStars}   ★★★ ${day.ThreeStars}", new Color(1f, 0.85f, 0.35f));
    }

    public static bool OrdersPanelOpen => Instance != null && Instance.listOpen;

    /// <summary>Text on screen kept off for now (pictures instead of words): the keys bar, the line about the other
    /// room under the top bar, the message toasts at the bottom.</summary>
    public static bool ShowControls = false, ShowOtherRoomLine = false, ShowToasts = false;

    public static void Toast(string message, Color color)
    {
        if (!ShowToasts) { Debug.Log("[Toast] " + message); return; }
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

        // ---- Controls hint: off (more room; the keys are in the tutorial and the pause menu) ----
        if (ShowControls)
        {
        var hintBg = UIFactory.Panel(root, "Controls", new Color32(20, 31, 48, 235), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 0), new Vector2(0, 46));
        UIFactory.Label(hintBg.transform, "Text", GameData.Players > 1
            ? "<color=#73BFFF><b>P1</b></color> <b>WASD</b> move  <b>Space</b> pick up  <b>E</b> work  <b>Tab</b> orders  <b>Esc</b> pause     " +
              "<color=#FF8C73><b>P2</b></color> <b>Arrows</b> move  <b>R-Ctrl</b> pick up  <b>R-Shift</b> work  <b>Enter</b> orders  <b>Bksp</b> pause     <b>B</b> shop"
            : "<b>WASD</b> move   <b>Space</b> pick up / put down / swap   <b>E</b> / <b>Click</b> work   <b>Tab</b> orders   <b>B</b> shop   <b>Esc</b> pause   <b>M</b> mute",
            23, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        laundryEvents = new LaundryEventHUD(root);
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
        // the day and its stars so far ("DAY 2 ★★☆" / "$230 · next ★ $600"); the score in free play
        scoreText = UIFactory.Label(t, "Score", "Score 0", 30, Info, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(380, 0), new Vector2(260, 0));
        scoreText.supportRichText = true;
        // on-time streak, small under the cash: "x3 ON TIME +30%" (empty with no streak; the cash moves up a bit)
        cashText.rectTransform.anchoredPosition = new Vector2(190, 9);
        streakText = UIFactory.Label(t, "Streak", "", 20, new Color(1f, 0.8f, 0.25f), TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(192, -22), new Vector2(200, 24));
        streakText.horizontalOverflow = HorizontalWrapMode.Overflow; // never a second line over the cash
        streakText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        streakRect = streakText.rectTransform;
        streakHome = streakRect.anchoredPosition;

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
            for (int p = 0; p < tk.Pile.Length; p++)
            {
                tk.Pile[p] = UIFactory.Panel(bg.transform, "Pile", Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -8), new Vector2(30, 30));
                tk.Pile[p].preserveAspect = true;
                tk.Pile[p].gameObject.SetActive(false);
            }
            tk.Title = UIFactory.Label(bg.transform, "Title", "", 24, new Color(0.15f, 0.12f, 0.2f), TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(62, -8), new Vector2(-70, 46));
            tk.Title.GetComponent<Shadow>().enabled = false;
            tk.Steps = UIFactory.Label(bg.transform, "Steps", "", 17, new Color(0.3f, 0.3f, 0.35f), TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -56), new Vector2(-24, 48));
            tk.Steps.GetComponent<Shadow>().enabled = false;
            var row = new GameObject("StepRow", typeof(RectTransform));
            tk.StepRow = (RectTransform)row.transform;
            tk.StepRow.SetParent(bg.transform, false);
            tk.StepRow.anchorMin = new Vector2(0, 1); tk.StepRow.anchorMax = new Vector2(1, 1); tk.StepRow.pivot = new Vector2(0, 1);
            tk.StepRow.anchoredPosition = new Vector2(12, -56); tk.StepRow.sizeDelta = new Vector2(-24, 46);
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
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.16f, 0.13f, 0.22f, 0.98f), new Vector2(0, 20), new Vector2(1100, 340));
        UIFactory.Label(box.transform, "Title", "PAUSED", 80, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(800, 110));
        UIFactory.Button(box.transform, "Resume", new Vector2(-340, -70), new Vector2(300, 84), new Color(0.25f, 0.6f, 0.35f), TogglePause);
        // game is already paused here, so the tutorial must not touch the time scale
        UIFactory.Button(box.transform, "Tutorial", new Vector2(0, -70), new Vector2(300, 84), new Color(0.3f, 0.45f, 0.7f), () => TutorialPanel.Open(false));
        UIFactory.Button(box.transform, "Main Menu", new Vector2(340, -70), new Vector2(300, 84), new Color(0.6f, 0.32f, 0.32f), GoToMenu);
        pausePanel.SetActive(false);
    }

    private void BuildResultPanel(Transform root)
    {
        var dim = UIFactory.Stretch(root, "ResultPanel", new Color(0.05f, 0.04f, 0.08f, 0.85f), true);
        resultPanel = dim.gameObject;
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.16f, 0.13f, 0.22f, 0.98f), new Vector2(0, 10), new Vector2(1100, 900));
        resultTitle = UIFactory.Label(box.transform, "Title", "CLOSING TIME!", 80, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(1060, 110));
        // a day: three big stars (filled one after the other), what was earned and the stats below
        resultStars = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            resultStars[i] = UIFactory.Panel(box.transform, "Star" + i, Color.white, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f),
                new Vector2((i - 1) * 150, -205 + (i == 1 ? 18 : 0)), new Vector2(120, 120));
            resultStars[i].sprite = PixelArt.Get("star_big");
            resultStars[i].preserveAspect = true;
        }
        resultText = UIFactory.Label(box.transform, "Result", "", 36, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 520));
        var red = new Color(0.6f, 0.32f, 0.32f);
        retryButton = UIFactory.Button(box.transform, "Play Again", new Vector2(-170, -350), new Vector2(300, 86), new Color(0.3f, 0.45f, 0.7f), Restart);
        menuButton = UIFactory.Button(box.transform, "Main Menu", new Vector2(170, -350), new Vector2(300, 86), red, GoToMenu);
        nextButton = UIFactory.Button(box.transform, "Next Day", new Vector2(0, -350), new Vector2(300, 86), new Color(0.25f, 0.6f, 0.35f), NextDay);
        resultPanel.SetActive(false);
    }

    public static string RecipeText()
    {
        return "<b>Recipes</b>  (stained clothes: Fix Bench first!)\n" +
               "T-shirt :  Washer → Dryer → Pack\n" +
               "Shirt   :  Washer → Clothesline → Iron → Pack\n" +
               "Sweater :  Hand Wash → Clothesline → Pack\n" +
               "Suit    :  Dry Cleaner → Iron → Pack\n" +
               "<color=#FFCC60>Mistake = -1★ + defect → Fix Bench, then continue.</color>";
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (streakSource != null) streakSource.OnStreakBroken -= StreakBroken;
    }

    private void StreakBroken(int had)
    {
        lostStreak = had;
        lostAt = Time.unscaledTime;
    }

    /// <summary>The on-time streak next to the cash: grows with a little pop, and when it is lost it shakes and fades
    /// out in grey.</summary>
    private void UpdateStreak()
    {
        var om = OrderManager.Instance;
        if (om != streakSource)
        {
            if (streakSource != null) streakSource.OnStreakBroken -= StreakBroken;
            streakSource = om;
            if (om != null) om.OnStreakBroken += StreakBroken;
        }
        int streak = om != null ? om.Streak : 0;
        if (streak != shownStreak)
        {
            if (streak > shownStreak) streakPopAt = Time.unscaledTime;
            shownStreak = streak;
        }
        float sinceLost = Time.unscaledTime - lostAt;
        if (streak == 0 && sinceLost < 1.4f)
        {
            // lost: shake, then fade out in grey
            float shake = sinceLost < 0.45f ? Mathf.Sin(sinceLost * 60f) * 7f * (1f - sinceLost / 0.45f) : 0f;
            streakRect.anchoredPosition = streakHome + new Vector2(shake, 0f);
            streakRect.localScale = Vector3.one;
            streakText.text = $"x{lostStreak} ON TIME";
            streakText.color = new Color(0.6f, 0.6f, 0.65f, Mathf.Clamp01((1.4f - sinceLost) / 0.6f));
            return;
        }
        streakRect.anchoredPosition = streakHome;
        if (streak == 0) { streakText.text = ""; return; }
        float pop = Time.unscaledTime - streakPopAt;
        streakRect.localScale = Vector3.one * (pop < 0.3f ? 1f + 0.25f * Mathf.Sin(pop / 0.3f * Mathf.PI) : 1f);
        bool maxed = streak >= GameData.Balance.tipStreakMax;
        streakText.color = maxed ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.8f, 0.25f);
        int rate = Mathf.RoundToInt(OrderManager.TipRate(streak) * 100);
        streakText.text = maxed ? $"x{streak} MAX TIP +{rate}%" : $"x{streak} ON TIME +{rate}%"; // one short line under the cash
    }

    private void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        if (gm.Endless)
        {
            // endless: how long the shop has stayed open; a new strike is announced
            timeText.text = gm.GetElapsedTime();
            timeText.color = Color.white;
            if (gm.Strikes > lastStrikes && gm.IsRunning)
            {
                int left = gm.StrikeLimit - gm.Strikes;
                if (left > 0) Toast(left == 1 ? "Strike! ONE more and the shop closes!" : $"Strike! {left} more and the shop closes.", left == 1 ? Bad : Warn);
                AudioManager.Play(AudioManager.Sfx.TimeUp, 0.6f, 1.4f);
            }
            lastStrikes = gm.Strikes;
        }
        else
        {
            timeText.text = gm.GetRemainingTime(); // time left today (the wall clocks show the shop's time of day)
            timeText.color = gm.GameTime < 30f && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? Bad : Color.white;
        }
        cashText.text = $"$ {gm.Cash}";
        scoreText.text = DayLine(gm);
        if (!introShown && Time.timeScale > 0f && !TutorialPanel.IsOpen && gm.IsRunning) ShowDayIntro();
        statsText.text = $"Delivered <color=#7CF080>{gm.ClothesDelivered}</color>   Ruined <color=#FF7A70>{gm.ClothesRuined}</color>   Left <color=#FFCC60>{gm.CustomersLost}</color>";

        UpdateStreak();
        UpdatePhase();
        UpdateRoomInfo();
        UpdateTickets();
        UpdateToasts();
        UpdateBanner();
        laundryEvents.Refresh(gm.IsRunning && !pausePanel.activeSelf && !ShopManager.IsOpen && !TutorialPanel.IsOpen);

        bool blocked = resultShown || TutorialPanel.IsOpen || ShopManager.IsOpen || ShopManager.ClosedFrame == Time.frameCount;
        // the order list (and the event cards): Tab, or Enter for P2 (right hand on the arrow keys)
        if ((Input.GetKeyDown(KeyCode.Tab) || (PlayerController.TwoPlayers && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))) && !blocked) ToggleOrdersPanel();
        // Esc closes the tutorial / shop first (they handle the key themselves)
        if ((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) && !blocked) TogglePause(); // Backspace: P2's Esc

        // last 30 seconds: switch to the hurry-up music
        if (gm.IsRunning && (gm.Endless ? gm.Strikes >= gm.StrikeLimit - 1 : gm.GameTime <= 30f)) AudioManager.PlayBgm(AudioManager.Bgm.Hurry);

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
        if (rm.BothRooms)
        {
            // two players: both rooms are on screen, nothing is "in the other room"
            roomText.text = "BOTH ROOMS";
            otherRoomText.text = "";
            return;
        }
        roomText.text = RoomManager.NameOf(rm.Current);
        otherRoomText.text = ShowOtherRoomLine ? OtherRoomNews(rm.Current) : ""; // the bell bubble at the door says it instead
    }

    /// <summary>What needs attention in the room you are NOT in.</summary>
    private string OtherRoomNews(Room current)
    {
        var parts = new List<string>();
        if (game == null) game = FindObjectOfType<GameBootstrap>();
        if (game == null) return "";
        if (current == Room.Front)
        {
            int done = 0;
            MachineStation urgent = null;
            foreach (var s in game.Stations)
            {
                if (s is MachineStation m)
                {
                    if (m.HasFinishedCloth) done++;
                    if (m.IsWarning && urgent == null) urgent = m;
                }
            }
            bool on = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.4f;
            string Blink(string s) => on ? $"<color=#FF5040>{s}</color>" : $"<color=#FF504000>{s}</color>";
            // most urgent first, in red and blinking: a fire, then a cloth about to be damaged
            int fires = StationFire.BurningCount;
            if (fires > 0) parts.Add(Blink(fires > 1 ? $"!! {fires} FIRES !!" : "!! FIRE !!"));
            if (urgent != null)
            {
                string name = urgent.Kind == MachineKind.Washer ? "the washer" : urgent.Kind == MachineKind.Dryer ? "the dryer" : "the dry cleaner";
                string what = urgent.NextHitIsFire ? $"{name} is about to catch fire"
                            : urgent.Kind == MachineKind.Washer ? $"the cloth in {name} is going moldy"
                            : $"{name} is about to overheat";
                parts.Add(Blink($"! {what}!"));
                done--;
            }
            if (done > 0) parts.Add($"{done} machine{(done > 1 ? "s" : "")} finished");
            if (game.FoldTable != null && game.FoldTable.OutOfBags) parts.Add("<color=#FF8060>Pack is out of bags</color>");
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
            // pop-ups are compact (name, price, patience); the open list shows every detail (one line per cloth)
            float h = listOpen ? 124f + ExtraRows(o) * StepRowH : 76f;
            SetCompact(tk, !listOpen, h);
            PlaceTicket(tk);
            y -= h + 8f;
            FillTicket(tk, o);
        }
    }

    /// <summary>Lines the open card needs beyond the usual two (an order of 3 clothes: one line each).</summary>
    /// <summary>Step rows the open card needs beyond the first: an order of several clothes has one row per cloth.</summary>
    private static int ExtraRows(Order o) => o.Multi ? Mathf.Max(0, o.Items.Count - 1) : 0;

    private static void SetCompact(Ticket tk, bool compact, float height)
    {
        tk.Root.sizeDelta = new Vector2(TicketWidth - 24, height);
        tk.Steps.rectTransform.sizeDelta = new Vector2(-24, 48 + (height - 124f));
        tk.Steps.enabled = !compact;
        tk.Where.enabled = false; // no "@ where / back in" line: the time bar says it
        tk.StepRow.gameObject.SetActive(!compact);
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
        if (o.Multi) { FillMultiTicket(tk, o); return; }
        ShowPile(tk, null);
        var cloth = o.Cloth;
        tk.Icon.sprite = PixelArt.Get(cloth.ArtKey);
        string stars = cloth.Stars < ClothBase.MaxStars ? $" <color=#D08A20>{new string('★', cloth.Stars)}{new string('☆', ClothBase.MaxStars - cloth.Stars)}</color>" : "";
        string vip = o.Vip ? "<color=#C8A000><b>VIP </b></color>" : "";
        int pay = OrderManager.Payout(o, cloth, out _);
        tk.Title.text = $"{vip}<b>{cloth.DisplayName}</b>  <size=20>${pay}</size>{stars}";
        tk.Steps.text = "";
        StepIcons(cloth, stepBuf);
        ShowSteps(tk, stepBuf);
        tk.Where.text = "@ " + WhereIs(o) + (o.Late ? "  <color=#D04030><b>CUSTOMER WAITING!</b></color>" : $"  <color=#6A7080>back in {Mathf.CeilToInt(o.TimeLeft)}s</color>");

        // the bar: time until the customer comes back; once they are back, how long they still wait
        float t = o.Late ? Mathf.Clamp01(o.TimeLeft / GameData.Balance.pickupWait) : Mathf.Clamp01(o.TimeLeft / o.TotalTime);
        tk.TimeFill.anchorMax = new Vector2(t, 1f);
        tk.TimeFillImg.color = o.Late ? Bad : t > 0.5f ? Good : t > 0.25f ? Warn : Bad;
        bool urgent = (o.Late || t < 0.25f) && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
        tk.Bg.color = urgent ? new Color(1f, 0.8f, 0.75f, 0.97f) : o.Vip ? new Color(1f, 0.95f, 0.75f, 0.97f) : TicketColor;
        // the cloth in the player's hands: its card is framed with corner brackets, like a picked cloth in the world
        var holder = PlayerController.HolderOf(cloth);
        bool held = holder != null;
        tk.Frame.enabled = held;
        if (held) tk.Frame.color = PlayerController.TwoPlayers ? holder.TagColor : HeldFrame;
        if (held) tk.Frame.rectTransform.localScale = Vector3.one * (1f + 0.015f * Mathf.Sin(Time.unscaledTime * 7f));
        if (BlindSteam.Active) Fog(tk, o, vip, pay);
    }

    // where each cloth of a pile sits in the 46 x 46 icon square (top-left corner, size): two overlap corner to
    // corner, three make a little heap - two at the back, one in front
    private static readonly Vector3[] Pile2 = { new Vector3(10, -8, 32), new Vector3(24, -22, 32) };
    private static readonly Vector3[] Pile3 = { new Vector3(9, -7, 28), new Vector3(29, -7, 28), new Vector3(19, -26, 28) };

    /// <summary>The icon square of a card for several clothes shows every one of them, overlapped; null = one cloth.</summary>
    private static void ShowPile(Ticket tk, Order o)
    {
        int n = 0;
        if (o != null) foreach (var c in o.Items) if (c != null) n++;
        n = Mathf.Min(n, tk.Pile.Length);
        bool pile = n >= 2;
        tk.Icon.enabled = !pile;
        var spots = n >= 3 ? Pile3 : Pile2;
        int i = 0;
        if (pile)
            foreach (var c in o.Items)
            {
                if (c == null || i >= n) continue;
                var img = tk.Pile[i];
                img.sprite = PixelArt.Get(c.ArtKey);
                img.rectTransform.anchoredPosition = new Vector2(spots[i].x, spots[i].y);
                img.rectTransform.sizeDelta = Vector2.one * spots[i].z;
                i++;
            }
        for (int k = 0; k < tk.Pile.Length; k++) tk.Pile[k].gameObject.SetActive(k < i);
    }

    /// <summary>Blind steam: the card shows no cloth, no steps, no place - only the order, the pay and the time.</summary>
    private static void Fog(Ticket tk, Order o, string vip, int pay)
    {
        tk.Icon.sprite = PixelArt.Get("steam_puff");
        ShowPile(tk, null);
        tk.Title.text = $"{vip}<b>???</b>  <size=20>${pay}</size>";
        tk.Steps.text = "<i>Lost in the steam...</i>";
        stepBuf.Clear();
        ShowSteps(tk, stepBuf);
        tk.Frame.enabled = false; // no hint which card the box in your hands belongs to
        tk.Where.text = "@ ???" + (o.Late ? "  <color=#D04030><b>CUSTOMER WAITING!</b></color>" : $"  <color=#6A7080>back in {Mathf.CeilToInt(o.TimeLeft)}s</color>");
    }

    /// <summary>An order of several clothes: "#7 3 clothes $250", then one line per cloth with its next step.</summary>
    private static void FillMultiTicket(Ticket tk, Order o)
    {
        tk.Icon.sprite = PixelArt.Get(o.Cloth != null ? o.Cloth.ArtKey : PixelArt.ClothKey(o.Type));
        ShowPile(tk, o);
        string vip = o.Vip ? "<color=#C8A000><b>VIP </b></color>" : "";
        tk.Title.text = $"{vip}<color={o.TagHex}><b>#{o.Id}</b></color> <b>{o.Items.Count} clothes</b>  <size=20>${OrderManager.OrderPayout(o)}</size>";
        // one row per cloth: its picture, then its whole process like a card of one cloth
        stepBuf.Clear();
        int row = 0;
        foreach (var c in o.Items)
        {
            if (c == null) continue;
            NextStation(c, out bool bagged, out _);
            stepBuf.Add(new StepIcon(c.ArtKey, bagged ? StepState.Done : StepState.Plain, false, row));
            StepIcons(c, rowBuf);
            for (int k = 0; k < rowBuf.Count; k++)
            {
                var s = rowBuf[k];
                stepBuf.Add(new StepIcon(s.Key, s.State, k == 0, row));
            }
            row++;
        }
        tk.Steps.text = "";
        ShowSteps(tk, stepBuf);
        int packed = BagRackStation.Instance != null ? BagRackStation.Instance.PackedOf(o) : 0;
        int bonusPct = Mathf.RoundToInt(OrderManager.MultiBonus(o.Items.Count) * 100f);
        string bag = (packed > 0 ? $"bag <b>{packed}/{o.Items.Count}</b> on the Bag Hooks" : "one bag on the Bag Hooks")
                   + (bonusPct > 0 ? $" <color=#3A9A4A>+{bonusPct}% all done</color>" : "");
        tk.Where.text = bag + (o.Late ? "  <color=#D04030><b>CUSTOMER WAITING!</b></color>" : $"  <color=#6A7080>back in {Mathf.CeilToInt(o.TimeLeft)}s</color>");

        float t = o.Late ? Mathf.Clamp01(o.TimeLeft / GameData.Balance.pickupWait) : Mathf.Clamp01(o.TimeLeft / o.TotalTime);
        tk.TimeFill.anchorMax = new Vector2(t, 1f);
        tk.TimeFillImg.color = o.Late ? Bad : t > 0.5f ? Good : t > 0.25f ? Warn : Bad;
        bool urgent = (o.Late || t < 0.25f) && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
        tk.Bg.color = urgent ? new Color(1f, 0.8f, 0.75f, 0.97f) : o.Vip ? new Color(1f, 0.95f, 0.75f, 0.97f) : TicketColor;
        PlayerController holder = null;
        foreach (var c in o.Items) if (c != null && (holder = PlayerController.HolderOf(c)) != null) break;
        tk.Frame.enabled = holder != null;
        if (holder != null) tk.Frame.color = PlayerController.TwoPlayers ? holder.TagColor : HeldFrame;
        if (tk.Frame.enabled) tk.Frame.rectTransform.localScale = Vector3.one * (1f + 0.015f * Mathf.Sin(Time.unscaledTime * 7f));
        if (BlindSteam.Active) Fog(tk, o, vip, OrderManager.OrderPayout(o));
    }

    /// <summary>One cloth of an order of several: the art key of where it goes next (null when it is in the bag).</summary>
    private static string NextStation(ClothBase c, out bool done, out bool alert)
    {
        done = alert = false;
        if (c.BagCarrier != null || (c.MultiOrder && c.BundleCount > 1) || c.IsFinished) { done = true; return null; }
        if (c.ReturnBagged) { done = true; return null; }
        if (c.IsBroken) { alert = true; return "fold"; }
        if (c.NeedsRepair || c.IsStained) { alert = true; return "fixbench"; }
        var proc = c.GetProcedure();
        return c.StepIndex < proc.Length ? ProcessStepUtil.StationArt(proc[c.StepIndex]) : "fold";
    }

    /// <summary>A cloth's steps as station pictures: done ones ticked, the current one marked, then the rest.</summary>
    private static void StepIcons(ClothBase cloth, List<StepIcon> list)
    {
        list.Clear();
        if (cloth.ReturnBagged || cloth.IsFinished) { list.Add(new StepIcon("counter_pickup", StepState.Now)); return; }
        if (cloth.NeedsRepair)
        {
            var mark = ClothBase.DefectMarkKey(cloth.CurrentDefect);
            list.Add(new StepIcon(mark ?? cloth.ArtKey, StepState.Alert)); // shrunk / faded / set-in stain have no mark: the cloth itself
            list.Add(new StepIcon("fixbench", StepState.Now));
            return;
        }
        if (cloth.IsBroken) { list.Add(new StepIcon("fold", StepState.Alert)); return; }
        if (cloth.IsStained) list.Add(new StepIcon("fixbench", StepState.Alert));
        var proc = cloth.GetProcedure();
        for (int i = 0; i < proc.Length; i++)
        {
            var state = i < cloth.StepIndex ? StepState.Done : i == cloth.StepIndex && !cloth.IsStained ? StepState.Now : StepState.Later;
            list.Add(new StepIcon(ProcessStepUtil.StationArt(proc[i]), state));
        }
    }

    private static readonly Color StepLater = new Color(0.55f, 0.56f, 0.62f, 0.55f);
    private static readonly Color StepDone = new Color(1f, 1f, 1f, 0.45f);

    /// <summary>Lay out the pictures in the card's step row (fewer pictures: bigger, up to 40 px).</summary>
    private const float StepRowH = 46f; // one row of step pictures on a card

    /// <summary>Lay out the pictures in the card's step rows (one row per cloth; fewer pictures: bigger, up to 40 px).
    /// An arrow goes between two pictures of a row, except after a Gap (the cloth at the head of its row).</summary>
    private static void ShowSteps(Ticket tk, List<StepIcon> list)
    {
        float width = TicketWidth - 48f, gap = 14f, groupGap = 10f; // gap: room for the little arrow between two steps
        // the size that fits the fullest row, the same for every row so the rows line up
        float size = 40f;
        int rows = 0;
        for (int start = 0; start < list.Count;)
        {
            int row = list[start].Row, n = 0, groups = 0;
            int i = start;
            for (; i < list.Count && list[i].Row == row; i++) { n++; if (i > start && list[i].Gap) groups++; }
            size = Mathf.Min(size, (width - gap * (n - 1 - groups) - groupGap * groups) / n);
            rows = Mathf.Max(rows, row + 1);
            start = i;
        }
        while (tk.StepIcons.Count < list.Count)
        {
            var slot = new StepSlot();
            slot.Icon = UIFactory.Panel(tk.StepRow, "Step", Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40)); // pivot in the middle: centred on the row, grows from its middle
            slot.Icon.preserveAspect = true;
            slot.Arrow = UIFactory.Panel(tk.StepRow, "Arrow", new Color(0.45f, 0.42f, 0.5f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            slot.Arrow.sprite = ArrowSprite(); // a drawn arrow: a font glyph sits on the baseline, not in the middle
            slot.Tick = UIFactory.Label(slot.Icon.transform, "Tick", "✓", 22, new Color(0.2f, 0.62f, 0.27f), TextAnchor.LowerRight,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4, -4), Vector2.zero);
            slot.Tick.GetComponent<Shadow>().enabled = false;
            tk.StepIcons.Add(slot);
        }
        float x = 0f;
        for (int i = 0; i < tk.StepIcons.Count; i++)
        {
            var slot = tk.StepIcons[i];
            bool on = i < list.Count;
            slot.Icon.gameObject.SetActive(on);
            if (!on) { slot.Arrow.gameObject.SetActive(false); continue; }
            var s = list[i];
            bool newRow = i == 0 || list[i - 1].Row != s.Row;
            if (newRow) x = 0f;
            else x += s.Gap ? groupGap : gap;
            float y = -StepRowH * 0.5f - s.Row * StepRowH;
            slot.Arrow.gameObject.SetActive(!newRow && !s.Gap);
            if (slot.Arrow.gameObject.activeSelf) slot.Arrow.rectTransform.anchoredPosition = new Vector2(x - gap * 0.5f, y);
            slot.Icon.rectTransform.anchoredPosition = new Vector2(x + size * 0.5f, y); // same middle line as the arrows
            slot.Icon.rectTransform.sizeDelta = new Vector2(size, size);
            x += size;
            slot.Icon.sprite = PixelArt.Icon(s.Key); // trimmed: every picture centred in its square
            slot.Icon.color = s.State == StepState.Later ? StepLater : s.State == StepState.Done ? StepDone : Color.white;
            slot.Tick.enabled = s.State == StepState.Done;
            float pulse = s.State == StepState.Now || s.State == StepState.Alert ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            slot.Icon.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
        }
    }

    private static Sprite arrowSprite;

    /// <summary>A small pixel arrow pointing right (between the steps on an order card), white: tinted by the Image.</summary>
    private static Sprite ArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        string[] rows = { "...#.", "....#", "#####", "....#", "...#." }; // top to bottom
        int w = 5, h = rows.Length;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                t.SetPixel(x, h - 1 - y, rows[y][x] == '#' ? Color.white : Color.clear);
        t.Apply();
        return arrowSprite = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Where a cloth is right now (order management panel).</summary>
    private static string WhereIs(Order o)
    {
        var c = o.Cloth;
        if (c == null) return "-";
        if (o.Customer != null && c.transform.parent == o.Customer.transform) return "customer in line";
        var holder = PlayerController.HolderOf(c);
        if (holder != null) return PlayerController.TwoPlayers ? $"<color=#2E8A3E><b>in {holder.Label}'s hands</b></color>" : "<color=#2E8A3E><b>in your hands</b></color>";
        if (c.CurrentStation != null) return $"{c.CurrentStation.Title} ({(c.CurrentStation.Room == Room.Front ? "front" : "workshop")})";
        if (c.GetComponentInParent<Assistant>() != null) return "carried by the runner";
        var stuck = StaticCling.StuckTo(c);
        if (stuck != null) return PlayerController.TwoPlayers ? $"<color=#2E8A3E><b>stuck to {stuck.Label}</b></color>" : "<color=#2E8A3E><b>stuck to you</b></color>";
        if (c.transform.parent == null) return "<color=#D08A20><b>on the floor</b></color>";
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
        // long messages stay up longer, so there is time to read them
        toasts.Insert(0, new Toasty { Text = t, Life = Mathf.Clamp(message.Length * 0.06f, 3.2f, 7f) });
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
        // stacked upwards, each as tall as its text (a long message wraps onto two lines without overlapping)
        float y = 0f;
        for (int i = 0; i < toasts.Count; i++)
        {
            var rt = toasts[i].Text.rectTransform;
            float h = Mathf.Max(40f, toasts[i].Text.preferredHeight + 4f);
            rt.sizeDelta = new Vector2(0f, h);
            rt.anchoredPosition = new Vector2(0, y);
            y += h + 2f;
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
        // two short lines: what happened to the clothes, where the money came from
        int lost = gm.CustomersLost + (om != null ? om.ActiveOrders.Count : 0);
        string stats =
            $"<color=#7CF080>{gm.ClothesDelivered} done</color>   <color=#FF7A70>{gm.ClothesRuined} ruined</color>   <color=#FFCC60>{lost} lost</color>\n" +
            $"<color=#AFC0D8>Pay +${gm.IncomePay}   Tips +${gm.TipsEarned}   Refunds & bags -${gm.Refunds + gm.Supplies}</color>\n";

        var day = GameData.Day;
        if (day == null)
        {
            // free play: the old closing screen
            resultTitle.text = "CLOSING TIME!";
            foreach (var st in resultStars) st.gameObject.SetActive(false);
            nextButton.gameObject.SetActive(false);
            resultText.rectTransform.anchoredPosition = new Vector2(0, 40);
            resultText.text = stats +
                $"Cash:  <color=#FFE066>${gm.Cash}</color>\n<size=60><b>Score: {gm.Score}</b></size>";
            return;
        }

        int earned = gm.EarnedToday;
        if (day.endless)
        {
            // endless: how long the shop stayed open and what it earned; no stars, no next day
            float lasted = gm.Elapsed;
            float oldTime = DayProgress.BestTime(GameData.DayCount);
            bool newMoney = DayProgress.RecordBest(GameData.DayCount, earned, lasted);
            AskName(GameData.DayCount, $"Endless: {GameManager.FormatTime(lasted)}  ${earned}");
            bool newTime = oldTime > 0f && lasted > oldTime;
            var wave = OrderManager.Instance != null && OrderManager.Instance.Phase != null ? OrderManager.Instance.Phase.name.Replace(" rush", "") : "";
            resultTitle.text = "SHOP CLOSED!";
            resultTitle.color = new Color(1f, 0.6f, 0.5f);
            foreach (var st in resultStars) st.gameObject.SetActive(false);
            nextButton.gameObject.SetActive(false);
            string NewBest(bool b) => b ? "  <size=30><color=#7CF080>NEW BEST!</color></size>" : "";
            resultText.rectTransform.anchoredPosition = new Vector2(0, 20);
            resultText.text =
                $"<size=28><color=#FF9A80>{gm.StrikeLimit} strikes: {gm.ClothesRuined} ruined, {gm.CustomersLost} gave up in line</color></size>\n" +
                $"<size=46><b>Lasted <color=#9FD8FF>{GameManager.FormatTime(lasted)}</color></b></size> <size=28>({wave})</size>{NewBest(newTime)}\n" +
                $"<size=46><b>Earned <color=#FFE066>${earned}</color></b></size>{NewBest(newMoney)}\n" +
                $"<size=26><color=#AFC0D8>Best: {GameManager.FormatTime(DayProgress.BestTime(GameData.DayCount))}  ·  ${DayProgress.BestMoney(GameData.DayCount)}</color></size>\n\n" +
                $"<size=26>{stats}</size>";
            PlaceButton(retryButton, -170);
            PlaceButton(menuButton, 170);
            return;
        }
        int stars = day.StarsFor(earned);
        bool best = DayProgress.RecordBest(GameData.DayIndex, earned);
        AskName(GameData.DayIndex, $"Day {GameData.DayIndex + 1}: ${earned}");
        DayProgress.Record(GameData.DayIndex, stars);
        bool last = GameData.DayIndex >= GameData.DayCount - 1;
        resultTitle.text = stars > 0 ? $"DAY {GameData.DayIndex + 1} DONE!" : $"DAY {GameData.DayIndex + 1}: NOT QUITE...";
        resultTitle.color = stars > 0 ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.6f, 0.5f);
        string Need(int n, int at) => stars >= n ? $"<color=#FFD040>{new string('★', n)} ${at}</color>" : $"<color=#7A7690>{new string('★', n)} ${at}</color>";
        string verdict = stars == 0 ? (DayProgress.AllOpen ? $"<color=#FF9A80>Earn ${day.OneStar} for a star.</color>" : $"<color=#FF9A80>Earn ${day.OneStar} for a star to open the next day.</color>")
                       : last ? (stars == 3 ? "<color=#7CF080>Every day done - you run the best laundromat in town!</color>" : "<color=#7CF080>That was the last day!</color>")
                       : stars == 3 ? "<color=#7CF080>Perfect day!</color>"
                       : DayProgress.AllOpen ? $"<color=#7CF080>${day.NextStarAt(earned)} for one more star - or on to Day {GameData.DayIndex + 2}!</color>"
                       : $"<color=#7CF080>Day {GameData.DayIndex + 2} is open!</color>";
        resultText.rectTransform.anchoredPosition = new Vector2(0, -20);
        resultText.text =
            $"<size=50><b>Earned today: <color=#FFE066>${earned}</color></b></size>{(best ? "  <size=30><color=#7CF080>NEW BEST!</color></size>" : "")}\n" +
            $"<size=28>{Need(1, day.OneStar)}     {Need(2, day.TwoStars)}     {Need(3, day.ThreeStars)}</size>\n" +
            $"<size=28>{verdict}</size>\n\n" +
            $"<size=26>{stats}</size>";

        // buttons: Next Day (when it opened) in the middle, Play Again / Main Menu beside it
        bool next = (stars > 0 || DayProgress.AllOpen) && !last;
        nextButton.gameObject.SetActive(next);
        PlaceButton(retryButton, next ? -340 : -170);
        PlaceButton(menuButton, next ? 340 : 170);
        StartCoroutine(PopStars(stars));
    }

    /// <summary>A new record: after the stars have popped, ask whose it is (shown on the card in Choose a Day).</summary>
    private void AskName(int day, string what)
    {
        if (!DayProgress.JustSetBest) return;
        StartCoroutine(AskNameLater(day, what));
    }

    private System.Collections.IEnumerator AskNameLater(int day, string what)
    {
        yield return new WaitForSecondsRealtime(1.6f);
        if (!resultShown) yield break;
        NameEntry.Show(resultPanel.transform, what, name => DayProgress.SetBestName(day, name));
    }

    /// <summary>Screenshots: hide the result screen so another round can be shown in the same scene.</summary>
    public void DebugHideResult()
    {
        resultShown = false;
        resultPanel.SetActive(false);
        introShown = true;
        lastStrikes = GameManager.Instance != null ? GameManager.Instance.Strikes : 0;
    }

    private static void PlaceButton(Button b, float x)
    {
        var rt = (RectTransform)b.transform;
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        var hg = b.GetComponent<HoverGrow>();
        if (hg != null)
        {
            hg.SetHome(rt.anchoredPosition);
            if (hg.Edge != null) hg.Edge.anchoredPosition = rt.anchoredPosition + new Vector2(0, -6);
        }
    }

    /// <summary>The stars fill in one after the other with a pop and a chime.</summary>
    private System.Collections.IEnumerator PopStars(int stars)
    {
        var empty = new Color(0.25f, 0.23f, 0.32f, 1f);
        foreach (var st in resultStars)
        {
            st.gameObject.SetActive(true);
            st.color = empty;
            st.rectTransform.localScale = Vector3.one;
        }
        yield return new WaitForSecondsRealtime(0.5f);
        for (int i = 0; i < stars; i++)
        {
            var st = resultStars[i];
            st.color = Color.white;
            AudioManager.Play(AudioManager.Sfx.Deliver, 0.8f, 1f + i * 0.15f);
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.3f;
                st.rectTransform.localScale = Vector3.one * (1f + 0.5f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            st.rectTransform.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    private void NextDay()
    {
        Time.timeScale = 1f;
        GameData.DayIndex = Mathf.Min(GameData.DayIndex + 1, GameData.DayCount - 1);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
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
