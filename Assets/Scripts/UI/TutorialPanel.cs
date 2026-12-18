using System;
using UnityEngine;
using UnityEngine.UI;
using EventKind = RandomEventManager.EventKind;

/// <summary>
/// 新手教學: a full-screen, page-by-page tutorial (Prev / Next / Skip).
/// Keyboard: Right/D/Enter = next, Left/A = previous, Esc = close.
/// Used from the main menu (TUTORIAL button), at the first game start, and from the pause menu.
/// While open inside the game, time is paused.
/// </summary>
public class TutorialPanel : MonoBehaviour
{
    private const string SeenKey = "Overwashed.TutorialSeen";

    private sealed class Page
    {
        public string Title;
        public string Intro;
        public TutorialCard[] Cards;
        public ClothType? Cloth;      // a page about one kind of cloth (its steps, animated)
        public int EventFrom = -1;    // a page of random events, each shown as a looping little scene
        public int EventCount;
        public bool Players;          // the keys of P1 and P2, drawn as keyboard keys
        public bool EventKeys;        // the number keys that start each random event at once
        public Action<RectTransform> Lesson;   // a page drawn by LessonDemo (orders, mistakes, money, the day's stars)
    }

    private sealed class TutorialCard
    {
        public readonly string Title;
        public readonly string Description;
        public readonly string Icon;
        public readonly string Key;

        public TutorialCard(string title, string description, string icon = null, string key = null)
        {
            Title = title;
            Description = description;
            Icon = icon;
            Key = key;
        }
    }

    private static readonly Page[] Pages =
    {
        new Page
        {
            Title = "Run the Laundromat",
            Intro = "Finish each order before the customer returns.",
            Cards = new[]
            {
                new TutorialCard("Move", "Walk around the shop.", key: "WASD"),
                new TutorialCard("Carry", "Pick up, drop or swap clothes.", key: "SPACE"),
                new TutorialCard("Work", "Tap or hold at a station.\nMouse clicks also work.", key: "E"),
                new TutorialCard("Orders", "Show all orders.", key: "TAB"),
                new TutorialCard("Pause", "Open the pause menu.", key: "ESC"),
            },
        },
        new Page { Title = "An Order, Start to End", Lesson = LessonDemo.BuildOrder },
        new Page { Title = "Orders of 2 or 3 Clothes", Lesson = LessonDemo.BuildMulti },
        new Page { Title = "T-Shirt", Cloth = ClothType.TShirt },
        new Page { Title = "Shirt", Cloth = ClothType.Shirt },
        new Page { Title = "Sweater", Cloth = ClothType.Sweater },
        new Page { Title = "Suit", Cloth = ClothType.Suit },
        new Page { Title = "Mistakes & Fixes", Lesson = LessonDemo.BuildMistakes },
        new Page { Title = "Money In & Out", Lesson = LessonDemo.BuildMoney },
        new Page { Title = "The Day's Stars", Lesson = LessonDemo.BuildDayStars },
        new Page
        {
            Title = "Hazards & Shop",
            Cards = new[]
            {
                new TutorialCard("Finished Machines", "Take clothes out promptly.\nPrevent mold and fires.", "washer"),
                new TutorialCard("Extinguisher", "Take it from the left wall.\nHold <b>E</b> at the fire.", "extinguisher"),
                new TutorialCard("Shop", "Press <b>B</b> to hire staff\nor buy upgrades.", "assistant"),
            },
        },
        new Page { Title = "Random Events", EventFrom = 0, EventCount = 6 },
        new Page { Title = "More Random Events", EventFrom = 6, EventCount = 6 },
        new Page { Title = "1 Player or 2 Players", Players = true },
        new Page { Title = "Event Keys", Intro = "During a shift, press a key to start that event right away.", EventKeys = true },
    };

    /// <summary>What to do in each random event (same order as EventInfo.All).</summary>
    private static readonly string[] EventHow =
    {
        "Use it on a machine\nto double its speed.",
        "Press <b>Space</b> to shoo them\nbefore they stain clothes.",
        "Time stands still.\nOnly you move (slowly).",
        "A machine runs 4x faster.\nCatch the clothes at its door!",
        "Protects the clothes:\nwrong steps cost no star.",
        "Pays double,\nbut comes back sooner.",
        "A washer foams over.\nSlide into things: dizzy!",
        "Your controls are reversed\nfor a few seconds.",
        "Machines stop, lights go out.\nHold <b>E</b> at the breaker box.",
        "Clothes hide in the steam.\nRemember which is which!",
        "<b>Q</b> (<b>/</b> for P2) stacks clothes.\nCarry 3, but slower.",
        "Loose clothes stick to you.\n<b>Space</b> feeds one in.",
    };

    public static TutorialPanel Current { get; private set; }
    public static bool IsOpen => Current != null && Current.gameObject.activeSelf;

    public static bool HasBeenSeen
    {
        get
        {
            try { return PlayerPrefs.GetInt(SeenKey, 0) == 1; }
            catch { return false; }
        }
    }

    private Text titleText;
    private Text pageText;
    private Text nextLabel;
    private Button prevButton;
    private RectTransform[] pageContents;
    private Vector2[] pageHome;
    private int page;
    private float flipAt = -10f, flipDir = 1f;   // page turn: the new page slides in from this side
    private RectTransform[] dots;                // one dot per page in the header
    private CanvasGroup[] pageFade;
    private bool pauseGame;
    private float previousTimeScale = 1f;
    private Action onClosed;

    /// <summary>Create and open the tutorial on top of everything.</summary>
    public static TutorialPanel Open(bool pauseGame, Action onClosed = null, int startPage = 0)
    {
        if (Current != null) Destroy(Current.gameObject);

        var canvas = UIFactory.CreateCanvas("Tutorial Canvas", 100);
        var panel = canvas.gameObject.AddComponent<TutorialPanel>();
        panel.pauseGame = pauseGame;
        panel.onClosed = onClosed;
        panel.Build(canvas.transform);
        Current = panel;

        if (pauseGame)
        {
            panel.previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        panel.ShowPage(startPage);
        return panel;
    }

    /// <summary>Open the tutorial at the page showing this random event (the main menu's event chips).</summary>
    public static TutorialPanel OpenAtEvent(RandomEventManager.EventKind kind)
    {
        int index = Array.FindIndex(EventInfo.All, e => e.Kind == kind);
        for (int p = 0; p < Pages.Length; p++)
            if (Pages[p].EventFrom >= 0 && index >= Pages[p].EventFrom && index < Pages[p].EventFrom + Pages[p].EventCount)
                return Open(false, null, p);
        return Open(false);
    }

    private void Build(Transform root)
    {
        UIFactory.Stretch(root, "Dim", new Color(0.03f, 0.02f, 0.06f, 0.9f), true);
        MenuBackdrop.Create(root, 0.7f); // bubbles and clothes drifting behind the card

        var card = UIFactory.Panel(root, "Card", new Color32(22, 35, 53, 250),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 860), true);
        UIFactory.Round(card);
        var t = card.transform;

        // header strip
        UIFactory.Panel(t, "Header", new Color32(103, 197, 186, 255), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            Vector2.zero, new Vector2(0, 12));

        UIFactory.Label(t, "Tag", "TUTORIAL", 26, new Color(0.6f, 0.85f, 1f), TextAnchor.UpperLeft,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -34), new Vector2(400, 40));
        pageText = UIFactory.Label(t, "Page", "", 26, new Color(0.75f, 0.75f, 0.85f), TextAnchor.UpperRight,
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -34), new Vector2(300, 40));
        titleText = UIFactory.Label(t, "Title", "", 64, new Color32(224, 244, 250, 255), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(1300, 90));

        pageContents = new RectTransform[Pages.Length];
        pageHome = new Vector2[Pages.Length];
        pageFade = new CanvasGroup[Pages.Length];
        for (int i = 0; i < Pages.Length; i++)
        {
            var setup = Pages[i];
            pageContents[i] = setup.Cloth.HasValue ? BuildClothPage(t, setup.Cloth.Value)
                            : setup.Lesson != null ? BuildLesson(t, setup)
                            : setup.Players ? BuildPlayers(t)
                            : setup.EventKeys ? BuildEventKeys(t, setup)
                            : setup.EventFrom >= 0 ? BuildEvents(t, setup)
                            : BuildCards(t, setup);
            pageHome[i] = pageContents[i].anchoredPosition;
            pageFade[i] = pageContents[i].gameObject.AddComponent<CanvasGroup>();
            pageContents[i].gameObject.SetActive(false);
        }

        // a dot per page along the bottom: the current one is big and green
        dots = new RectTransform[Pages.Length];
        for (int i = 0; i < Pages.Length; i++)
        {
            var dot = UIFactory.Panel(t, "Dot", new Color(0.45f, 0.5f, 0.62f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f),
                new Vector2((i - (Pages.Length - 1) * 0.5f) * 26f, 30f), new Vector2(12f, 12f));
            UIFactory.Round(dot, "ui_button");
            dots[i] = dot.rectTransform;
        }

        // navigation
        prevButton = UIFactory.Button(t, "< Prev", new Vector2(-450, -340), new Vector2(240, 80), new Color(0.35f, 0.35f, 0.45f), Prev);
        UIFactory.Button(t, "Skip", new Vector2(0, -340), new Vector2(200, 70), new Color(0.3f, 0.28f, 0.36f), Close);
        var next = UIFactory.Button(t, "Next >", new Vector2(450, -340), new Vector2(240, 80), new Color(0.25f, 0.6f, 0.35f), Next);
        nextLabel = next.GetComponentInChildren<Text>();
    }

    private static RectTransform BuildCards(Transform parent, Page tutorialPage)
    {
        var top = new Vector2(0.5f, 1f);
        var root = UIFactory.Rect(parent, tutorialPage.Title + " cards", top, top, top,
            new Vector2(0f, -198f), new Vector2(1300f, 476f));

        if (!string.IsNullOrEmpty(tutorialPage.Intro))
        {
            UIFactory.Label(root, "Goal", tutorialPage.Intro, 26, new Color32(187, 211, 230, 255),
                TextAnchor.MiddleCenter, top, top, top, new Vector2(0f, 44f), new Vector2(1000f, 40f));
        }

        var cards = tutorialPage.Cards;
        int columns = cards.Length > 4 ? 3 : 2;
        float width = columns == 3 ? 410f : 502f;
        const float height = 220f;
        const float gap = 20f;
        for (int i = 0; i < cards.Length; i++)
        {
            var item = cards[i];
            int row = i / columns;
            int inRow = Mathf.Min(columns, cards.Length - row * columns);
            float x = (i % columns - (inRow - 1) * 0.5f) * (width + gap);
            var tile = UIFactory.Round(UIFactory.Panel(root, item.Title, new Color32(38, 55, 77, 255),
                top, top, top, new Vector2(x, -row * (height + gap)), new Vector2(width, height)));
            UIPopIn.On(tile, 0.07f * i);

            var badge = UIFactory.Round(UIFactory.Panel(tile.transform, "Badge", new Color32(27, 41, 60, 255),
                top, top, top, new Vector2(0f, -19f), new Vector2(item.Icon == null ? 125f : 112f, 78f)));
            if (item.Icon != null)
            {
                var center = Vector2.one * 0.5f;
                var icon = UIFactory.Panel(badge.transform, "Icon", Color.white, center, center, center,
                    Vector2.zero, new Vector2(86f, 60f));
                icon.sprite = PixelArt.Get(item.Icon);
                icon.preserveAspect = true;
            }
            else
            {
                UIFactory.Label(badge.transform, "Key", item.Key, 26, new Color32(142, 231, 206, 255),
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            }

            var title = UIFactory.Label(tile.transform, "Title", item.Title, 32, Color.white, TextAnchor.MiddleCenter,
                top, top, top, new Vector2(0f, -102f), new Vector2(width - 30f, 41f));
            title.fontStyle = FontStyle.Bold;
            var description = UIFactory.Label(tile.transform, "Description", item.Description, 24,
                new Color32(201, 219, 234, 255), TextAnchor.MiddleCenter,
                top, top, top, new Vector2(0f, -145f), new Vector2(width - 34f, 64f));
            description.verticalOverflow = VerticalWrapMode.Truncate;
        }

        return root;
    }

    // ---------------- one kind of cloth ----------------

    private static RectTransform BuildClothPage(Transform card, ClothType type)
    {
        var top = new Vector2(0.5f, 1f);
        var root = UIFactory.Rect(card, type + " page", top, top, top, new Vector2(0f, -150f), new Vector2(1300f, 520f));
        // a real cloth of that kind for its procedure, price and texts (each cloth needs its own GameObject)
        var go = new GameObject("TutorialCloth");
        ClothBase cloth;
        switch (type)
        {
            case ClothType.Shirt: cloth = go.AddComponent<Shirt>(); break;
            case ClothType.Sweater: cloth = go.AddComponent<Sweater>(); break;
            case ClothType.Suit: cloth = go.AddComponent<Suit>(); break;
            default: cloth = go.AddComponent<TShirt>(); break;
        }
        ClothDemo.Build(root, cloth);
        Destroy(go);
        return root;
    }

    private static RectTransform BuildLesson(Transform card, Page setup)
    {
        var top = new Vector2(0.5f, 1f);
        var root = UIFactory.Rect(card, setup.Title, top, top, top, new Vector2(0f, -150f), new Vector2(1300f, 520f));
        setup.Lesson(root);
        return root;
    }

    // ---------------- 1 or 2 players: the keys ----------------

    private static RectTransform BuildPlayers(Transform card)
    {
        var top = new Vector2(0.5f, 1f);
        var mid = new Vector2(0.5f, 0.5f);
        var root = UIFactory.Rect(card, "Players", top, top, top, new Vector2(0f, -150f), new Vector2(1300f, 520f));
        Color p1 = new Color32(115, 191, 255, 255), p2 = new Color32(255, 140, 115, 255);
        for (int k = 0; k < 2; k++)
        {
            bool second = k == 1;
            var panel = UIFactory.Round(UIFactory.Panel(root, second ? "P2" : "P1", new Color32(38, 55, 77, 255), top, top, mid,
                new Vector2(second ? 320f : -320f, -215f), new Vector2(600f, 420f)));
            var t = (RectTransform)panel.transform;
            UIPopIn.On(panel, 0.08f * k);
            var who = UIFactory.Panel(t, "Player", second ? new Color(1f, 0.82f, 0.75f) : Color.white, mid, mid, mid, new Vector2(-60f, 160f), new Vector2(56f, 66f));
            who.sprite = PixelArt.Icon("player");
            who.preserveAspect = true;
            UIFactory.Label(t, "Name", second ? "P2" : "P1", 48, second ? p2 : p1, TextAnchor.MiddleLeft, mid, mid, mid, new Vector2(40f, 160f), new Vector2(120f, 60f)).fontStyle = FontStyle.Bold;

            // move: WASD or the arrows, laid out like on the keyboard
            string[] keys = second ? new[] { "", "", "", "" } : new[] { "W", "A", "S", "D" };
            float[] turn = { 90f, 180f, 270f, 0f }; // the arrow keys get a drawn arrow
            for (int i = 0; i < 4; i++)
            {
                var cap = Key(t, keys[i], i == 0 ? new Vector2(-150f, 92f) : new Vector2(-150f + (i - 2) * 60f, 32f), 54f);
                if (!second) continue;
                var a = UIFactory.Panel(cap, "Arrow", new Color32(40, 46, 64, 255), mid, mid, mid, Vector2.zero, new Vector2(24f, 24f));
                a.sprite = UIDemo.ArrowSprite();
                a.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn[i]);
            }
            Action(t, "Move", new Vector2(150f, 62f));
            Key(t, second ? "R-Ctrl" : "Space", new Vector2(-150f, -60f), second ? 150f : 210f);
            Action(t, "Grab / Drop", new Vector2(150f, -60f));
            Key(t, second ? "R-Shift" : "E", new Vector2(-150f, -150f), second ? 150f : 54f);
            Action(t, "Hold: work", new Vector2(150f, -150f));
        }
        UIFactory.Label(root, "Note", "1 player: P1's keys.   2 players: 2x customers, higher star goals.", 24, new Color32(187, 211, 230, 255),
            TextAnchor.MiddleCenter, top, top, top, new Vector2(0f, -446f), new Vector2(1250f, 36f));
        return root;
    }

    // ---------------- the keys that start each random event ----------------

    private static RectTransform BuildEventKeys(Transform card, Page setup)
    {
        var top = new Vector2(0.5f, 1f);
        var mid = new Vector2(0.5f, 0.5f);
        var root = UIFactory.Rect(card, "Event keys", top, top, top, new Vector2(0f, -170f), new Vector2(1300f, 500f));
        UIFactory.Label(root, "Intro", setup.Intro, 24, new Color32(187, 211, 230, 255), TextAnchor.MiddleCenter,
            top, top, top, new Vector2(0f, 20f), new Vector2(1200f, 34f));
        const int columns = 4;
        const float w = 305f, h = 140f, gap = 14f;
        var all = EventInfo.All;
        for (int i = 0; i < all.Length; i++)
        {
            int row = i / columns, col = i % columns;
            var tile = UIFactory.Round(UIFactory.Panel(root, all[i].Name, new Color32(38, 55, 77, 255), top, top, mid,
                new Vector2((col - 1.5f) * (w + gap), -h * 0.5f - 20f - row * (h + gap)), new Vector2(w, h)));
            var t = (RectTransform)tile.transform;
            UIPopIn.On(tile, 0.03f * i);
            Key(t, EventHotkeys.KeyLabel(i), new Vector2(-104f, 22f), 60f);
            UIDemo.Pic(t, all[i].Icon, new Vector2(40f, 22f), 54f);
            var name = UIFactory.Label(t, "Name", all[i].Name, 22, all[i].Color, TextAnchor.MiddleCenter, mid, mid, mid,
                new Vector2(0f, -40f), new Vector2(w - 16f, 34f));
            name.fontStyle = FontStyle.Bold;
        }
        // under the grid: these keys are extra, a player can leave them alone
        UIFactory.Label(root, "Optional", "<color=#8EE7CE><b>Optional</b></color>  For testing and demos only. You never need them: skip this page and just play.",
            22, new Color32(160, 178, 198, 255), TextAnchor.MiddleCenter, top, top, top, new Vector2(0f, -500f), new Vector2(1250f, 34f));
        return root;
    }

    /// <summary>A keyboard key: a light cap on a darker base.</summary>
    private static RectTransform Key(RectTransform parent, string label, Vector2 pos, float width)
    {
        var mid = new Vector2(0.5f, 0.5f);
        UIFactory.Round(UIFactory.Panel(parent, "Key base", new Color32(120, 128, 150, 255), mid, mid, mid, pos + new Vector2(0f, -5f), new Vector2(width, 54f)));
        var cap = UIFactory.Round(UIFactory.Panel(parent, "Key " + label, new Color32(232, 236, 244, 255), mid, mid, mid, pos, new Vector2(width, 50f)));
        var l = UIFactory.Label(cap.transform, "Label", label, label.Length > 2 ? 22 : 28, new Color32(40, 46, 64, 255), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyle.Bold;
        var sh = l.GetComponent<Shadow>();
        if (sh != null) sh.enabled = false;
        return cap.rectTransform;
    }

    private static void Action(RectTransform parent, string text, Vector2 pos)
    {
        var mid = new Vector2(0.5f, 0.5f);
        UIFactory.Label(parent, "Action", text, 26, Color.white, TextAnchor.MiddleLeft, mid, mid, mid, pos + new Vector2(60f, 0f), new Vector2(300f, 40f));
    }

    // ---------------- random events, each a looping little scene ----------------

    private RectTransform BuildEvents(Transform card, Page setup)
    {
        var top = new Vector2(0.5f, 1f);
        var root = UIFactory.Rect(card, setup.Title + " events", top, top, top, new Vector2(0f, -170f), new Vector2(1300f, 500f));
        if (!string.IsNullOrEmpty(setup.Intro))
            UIFactory.Label(root, "Intro", setup.Intro, 24, new Color32(187, 211, 230, 255), TextAnchor.MiddleCenter,
                top, top, top, new Vector2(0f, 26f), new Vector2(1000f, 34f));
        const int columns = 3;
        const float w = 412f, h = 238f, gap = 18f;
        for (int i = 0; i < setup.EventCount; i++)
        {
            int index = setup.EventFrom + i;
            if (index >= EventInfo.All.Length) break;
            var info = EventInfo.All[index];
            int row = i / columns, col = i % columns;
            var tile = UIFactory.Round(UIFactory.Panel(root, info.Name, new Color32(38, 55, 77, 255), top, top, top,
                new Vector2((col - 1) * (w + gap), -row * (h + gap)), new Vector2(w, h)));
            var tt = (RectTransform)tile.transform;
            UIPopIn.On(tile, 0.06f * i);
            // click the tile: the event in detail
            tile.raycastTarget = true; // the tile itself takes the click (its pictures don't)
            var open = tile.gameObject.AddComponent<Button>();
            open.transition = Selectable.Transition.None;
            int which = index;
            open.onClick.AddListener(() => { AudioManager.Play(AudioManager.Sfx.Click, 0.7f); ShowEventDetail(which); });
            var stageHolder = UIFactory.Rect(tt, "Demo", top, top, top, new Vector2(0f, -10f), new Vector2(w - 20f, 136f));
            stageHolder.pivot = new Vector2(0.5f, 1f);
            var stageRoot = UIFactory.Rect(stageHolder, "Centre", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - 20f, 136f));
            EventDemo.Create(stageRoot, info.Kind, new Vector2(w - 20f, 136f));
            // the event's colour along the stage's bottom edge, its icon and name
            UIFactory.Panel(tt, "Colour", info.Color, top, top, top, new Vector2(0f, -146f), new Vector2(w - 20f, 4f));
            UIDemo.Pic(tt, info.Icon, new Vector2(-w * 0.5f + 34f, h * 0.5f - 168f), 32f);
            var title = UIFactory.Label(tt, "Name", info.Name, 26, info.Color, TextAnchor.MiddleLeft, top, top, top,
                new Vector2(8f, -153f), new Vector2(w - 110f, 30f));
            title.fontStyle = FontStyle.Bold;
            var how = UIFactory.Label(tt, "How", index < EventHow.Length ? EventHow[index] : "", 18, new Color32(201, 219, 234, 255),
                TextAnchor.MiddleCenter, top, top, top, new Vector2(0f, -186f), new Vector2(w - 24f, 46f));
            how.verticalOverflow = VerticalWrapMode.Overflow;
            how.lineSpacing = 0.9f;
            // a small "more" badge in the stage's corner says the tile opens
            var more = UIFactory.Round(UIFactory.Panel(tt, "More", new Color32(22, 35, 53, 230), top, top, new Vector2(1f, 1f),
                new Vector2(w * 0.5f - 16f, -16f), new Vector2(40f, 40f)));
            UIFactory.Label(more.transform, "Plus", "+", 30, info.Color, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).fontStyle = FontStyle.Bold;
        }
        return root;
    }


    // ---------------- one random event in detail (click its tile on the events pages) ----------------

    // what happens / what to do, one pair per event in EventInfo.All's order
    private static readonly string[,] EventDetail =
    {
        { "A toolbox drops somewhere in the workshop.", "Carry it to a washer, dryer or dry cleaner and press <b>Space</b>: that machine runs 2x faster." },
        { "A kid runs in and smears a stain on a loose cloth.", "Walk up and press <b>Space</b> (P2 <b>R-Ctrl</b>) to shoo them. Stained? Fix Bench." },
        { "Everything stops: customers, machines, the clock.", "Only you move (slowly). Sort things out, carry clothes where they go." },
        { "One machine runs 4x fast and shoots each cloth out the door.", "Stand at its door with free hands to catch them. Missed? Pick it up off the floor." },
        { "A shield on every cloth for a while.", "Wrong machine or washing a stain costs no star. Fires, mold and the iron still hurt." },
        { "A VIP leaves an order: it pays double.", "Do it first: the VIP comes back sooner and won't wait long." },
        { "A washer foams over and the floor gets slippery.", "Walk around the foam. Slide into something and you are dizzy for a moment." },
        { "A lavender smell fills the shop.", "Your controls are reversed: left is right, up is down. Move slowly." },
        { "The power goes out: back-room machines stop, lights go dark.", "Hold <b>E</b> (P2 <b>R-Shift</b>) at the breaker box. The machines carry on where they stopped." },
        { "Steam hides the clothes and the order cards.", "Remember which cloth is which. It clears after a few seconds." },
        { "You get a double-deck basket to carry up to 3 clothes.", "<b>Q</b> (P2 <b>/</b>) collects a cloth, <b>Space</b> puts the top one down. Each extra one slows you." },
        { "You turn magnetic: loose clothes you pass stick to you in a chain.", "At a station press <b>Space</b> (P2 <b>R-Ctrl</b>) to feed one in. Leftovers drop at the end." },
    };

    private RectTransform popup;
    private int popupIndex = -1;

    private static string EventLength(EventKind k)
    {
        var B = GameData.Balance;
        switch (k)
        {
            case EventKind.Kit: return "Until it is used";
            case EventKind.Kid: return "Until shooed";
            case EventKind.Vip: return "One order";
            case EventKind.Power: return "Until the breaker is on";
            case EventKind.Foam: return "Until the foam drains";
            case EventKind.Focus: return $"{B.focusTime:0} seconds";
            case EventKind.Overclock: return $"{B.overclockTime:0} seconds";
            case EventKind.Nano: return $"{B.nanoDuration:0} seconds";
            case EventKind.Lavender: return $"{B.lavenderTime:0} seconds";
            case EventKind.Steam: return $"{B.steamTime:0} seconds";
            case EventKind.Basket: return $"{B.basketDuration:0} seconds";
            case EventKind.Static: return $"{B.staticTime:0} seconds";
        }
        return "";
    }

    private static string FirstDay(EventKind k)
    {
        var days = GameData.Balance.days;
        for (int d = 0; d < days.Count; d++)
            if (days[d] != null && days[d].Allows(k)) return $"From Day {d + 1}";
        return "Endless";
    }

    /// <summary>Open the big card of one event over the tutorial: a large looping scene, what happens, what to
    /// do, how long it lasts and from which day. ←/→ go through the events, Esc or Close goes back.</summary>
    private void ShowEventDetail(int index)
    {
        if (popup != null) Destroy(popup.gameObject);
        popupIndex = Mathf.Clamp(index, 0, EventInfo.All.Length - 1);
        var info = EventInfo.All[popupIndex];
        var mid = new Vector2(0.5f, 0.5f);

        popup = UIFactory.Rect(transform, "Event detail", Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
        var dim = UIFactory.Stretch(popup, "Dim", new Color(0.02f, 0.02f, 0.05f, 0.82f), true);
        var dimButton = dim.gameObject.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(CloseEventDetail);

        var box = UIFactory.Round(UIFactory.Panel(popup, "Box", new Color32(22, 35, 53, 252), mid, mid, mid,
            Vector2.zero, new Vector2(1200f, 760f), true));
        var b = box.transform;
        UIPopIn.On(box, 0f);
        UIFactory.Panel(b, "Header", info.Color, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 12));

        // name with the icon in front of it
        UIDemo.Pic((RectTransform)b, info.Icon, new Vector2(-260f, 320f), 64f);
        var name = UIFactory.Label(b, "Name", info.Name, 52, info.Color, TextAnchor.MiddleLeft, mid, mid, mid,
            new Vector2(130f, 320f), new Vector2(720f, 70f));
        name.fontStyle = FontStyle.Bold;
        UIFactory.Label(b, "Count", $"{popupIndex + 1} / {EventInfo.All.Length}", 24, new Color(0.7f, 0.74f, 0.85f),
            TextAnchor.MiddleRight, mid, mid, mid, new Vector2(500f, 320f), new Vector2(150f, 40f));

        // the scene, big
        var stage = UIFactory.Rect(b, "Demo", mid, mid, mid, new Vector2(0f, 105f), new Vector2(1000f, 330f));
        var demo = EventDemo.Create(stage, info.Kind, new Vector2(400f, 132f));
        demo.transform.localScale = Vector3.one * 2.5f;
        UIFactory.Panel(b, "Colour", info.Color, mid, mid, mid, new Vector2(0f, -66f), new Vector2(1000f, 5f));

        // three facts
        string[] heads = { "What happens", "What to do", "When" };
        string[] bodies =
        {
            EventDetail[popupIndex, 0],
            EventDetail[popupIndex, 1],
            $"{FirstDay(info.Kind)}\n{EventLength(info.Kind)}",
        };
        for (int i = 0; i < 3; i++)
        {
            var tile = UIFactory.Round(UIFactory.Panel(b, heads[i], new Color32(38, 55, 77, 255), mid, mid, mid,
                new Vector2((i - 1) * 330f, -172f), new Vector2(316f, 180f)));
            var head = UIFactory.Label(tile.transform, "Head", heads[i], 24, info.Color, TextAnchor.MiddleCenter,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0f, -8f), new Vector2(0f, 32f));
            head.fontStyle = FontStyle.Bold;
            var body = UIFactory.Label(tile.transform, "Body", bodies[i], 21, new Color32(214, 228, 240, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, mid, new Vector2(0f, -16f), new Vector2(-16f, -48f));
            body.lineSpacing = 0.95f;
        }

        UIFactory.Button(b, "<", new Vector2(-440f, -320f), new Vector2(120f, 64f), new Color(0.35f, 0.35f, 0.45f), () => StepEventDetail(-1));
        UIFactory.Button(b, "Close", new Vector2(0f, -320f), new Vector2(220f, 64f), new Color(0.25f, 0.6f, 0.35f), CloseEventDetail);
        UIFactory.Button(b, ">", new Vector2(440f, -320f), new Vector2(120f, 64f), new Color(0.35f, 0.35f, 0.45f), () => StepEventDetail(1));
    }

    private void StepEventDetail(int dir)
    {
        int n = EventInfo.All.Length;
        ShowEventDetail((popupIndex + dir + n) % n);
    }

    private void CloseEventDetail()
    {
        if (popup != null) Destroy(popup.gameObject);
        popup = null;
        popupIndex = -1;
    }
    private void ShowPage(int index)
    {
        int target = Mathf.Clamp(index, 0, Pages.Length - 1);
        flipDir = target >= page ? 1f : -1f;
        flipAt = Time.unscaledTime;
        pageContents[page].gameObject.SetActive(false);
        page = target;
        pageContents[page].gameObject.SetActive(true);
        titleText.text = Pages[page].Title;
        pageText.text = $"{page + 1} / {Pages.Length}";
        prevButton.gameObject.SetActive(page > 0);
        nextLabel.text = page == Pages.Length - 1 ? "Let's go!" : "Next >";
    }

    public void NextPage() => Next();
    public int PageCount => Pages.Length;

    private void Next()
    {
        if (page >= Pages.Length - 1) Close();
        else ShowPage(page + 1);
    }

    private void Prev()
    {
        ShowPage(page - 1);
    }

    public void Close()
    {
        // automated screenshot runs must not mark the tutorial as seen on this machine
        if (!DebugTools.HasArg("-autoshot"))
        {
            try
            {
                PlayerPrefs.SetInt(SeenKey, 1);
                PlayerPrefs.Save();
            }
            catch { /* not critical */ }
        }

        if (pauseGame) Time.timeScale = previousTimeScale;
        if (Current == this) Current = null;
        var callback = onClosed;
        Destroy(gameObject);
        callback?.Invoke();
    }

    /// <summary>Page turn (the new page slides in and fades up, the title pops) and the page dots.</summary>
    private void Animate()
    {
        float k = Mathf.Clamp01((Time.unscaledTime - flipAt) / 0.35f);
        float e = 1f - (1f - k) * (1f - k) * (1f - k);
        pageContents[page].anchoredPosition = pageHome[page] + new Vector2((1f - e) * 160f * flipDir, 0f);
        pageFade[page].alpha = e;
        for (int i = 0; i < dots.Length; i++)
        {
            bool on = i == page;
            float s = on ? 1.6f : 1f;
            dots[i].localScale = new Vector3(s, s, 1f);
            dots[i].GetComponent<Image>().color = on ? new Color32(103, 197, 186, 255) : i < page ? new Color(0.35f, 0.55f, 0.6f) : new Color(0.32f, 0.36f, 0.46f);
        }
    }

    private void Update()
    {
        Animate();
        if (popup != null)
        {
            // the event card is open: arrows go through the events, Esc / Enter / Backspace go back to the page
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) StepEventDetail(1);
            else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) StepEventDetail(-1);
            else if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) ||
                     Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) CloseEventDetail();
            return;
        }
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Next();
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            if (page > 0) Prev();
        }
        else if ((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)))
        {
            Close();
        }
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
