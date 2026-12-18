using System;
using UnityEngine;
using UnityEngine.UI;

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
                new TutorialCard("Pause", "Open the pause menu.", key: "ESC"),
            },
        },
        new Page
        {
            Title = "Front Desk & Workshop",
            Cards = new[]
            {
                new TutorialCard("Drop-off", "Hear the bell? Press <b>E</b>\nto take the order.", "counter_h"),
                new TutorialCard("Workshop", "Go through the door\nto reach the machines.", "door"),
                new TutorialCard("Pack", "Bag the clothes by the door\nbefore delivery.", "fold"),
                new TutorialCard("Pickup", "Deliver bagged clothes here\nto get paid.", "counter_pickup"),
                new TutorialCard("Order Card", "See steps and return time.\n<b>Tab</b> opens all orders.", "order_card"),
            },
        },
        new Page { Title = "Recipes" },
        new Page
        {
            Title = "Quality & Returns",
            Cards = new[]
            {
                new TutorialCard("Stars", "Mistakes cost one star.\nZero stars means ruined.", "star_big"),
                new TutorialCard("Fix Bench", "Hold <b>E</b> to repair the defect.\nResume from the same step.", "fixbench"),
                new TutorialCard("Finished Bag", "Fold and use a green bag.", "bag_done"),
                new TutorialCard("Unfinished Bag", "Hold <b>E</b> at Pack to bag it.\nGive a partial refund.", "bag_unfinished"),
                new TutorialCard("Ruined Bag", "Bag ruined clothes at Pack.\nCompensate the customer.", "bag_ruined"),
                new TutorialCard("Late Pickup", "Waiting customers pay half.\nFurious customers pay 25%.", "order_card"),
            },
        },
        new Page
        {
            Title = "Hazards & Shop",
            Cards = new[]
            {
                new TutorialCard("Finished Machines", "Take clothes out promptly.\nPrevent mold and fires.", "washer"),
                new TutorialCard("Extinguisher", "Take it from the left wall.\nHold <b>E</b> at the fire.", "extinguisher"),
                new TutorialCard("Kid", "Press <b>Space</b> to shoo them\nbefore they stain clothes.", "kid"),
                new TutorialCard("VIP", "Pays double. Returns sooner.", "vip"),
                new TutorialCard("Upgrade Kit", "Use it on a machine\nto double its speed.", "kit"),
                new TutorialCard("Shop", "Press <b>B</b> to hire staff\nor buy upgrades.", "assistant"),
            },
        },
        new Page
        {
            Title = "Temporary Events",
            Cards = new[]
            {
                new TutorialCard("Nano Detergent", "Protects clothing quality.\nFollow the recipe as usual.", "event_nano"),
                new TutorialCard("Double-Deck Basket", "Press <b>Q</b> (<b>/</b> for P2) to stack.\nCarry 3. Extra pieces slow you.", "event_basket"),
                new TutorialCard("Foam Apocalypse", "A bubbling washer foams over.\nSlide into something and you get dizzy!", "event_foam"),
                new TutorialCard("Power Cut", "Machines stop, lights go out.\nHold <b>E</b> at the breaker box.", "event_blackout"),
            },
        },
        new Page
        {
            Title = "More Events",
            Cards = new[]
            {
                new TutorialCard("Focus Time", "Time stands still for a moment.\nOnly you move (slowly).", "event_focus"),
                new TutorialCard("Overclock", "A machine runs 4x faster.\nCatch the clothes at its door!", "event_overclock"),
                new TutorialCard("Lavender Haze", "Your controls are reversed\nfor a few seconds.", "event_lavender"),
                new TutorialCard("Blind Steam", "Clothes hide in the steam.\nRemember which is which!", "event_steam"),
                new TutorialCard("Static Cling", "Loose clothes stick to you.\n<b>Space</b> feeds one in.", "event_static"),
            },
        },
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
    private int page;
    private bool pauseGame;
    private float previousTimeScale = 1f;
    private Action onClosed;

    /// <summary>Create and open the tutorial on top of everything.</summary>
    public static TutorialPanel Open(bool pauseGame, Action onClosed = null)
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
        panel.ShowPage(0);
        return panel;
    }

    private void Build(Transform root)
    {
        UIFactory.Stretch(root, "Dim", new Color(0.03f, 0.02f, 0.06f, 0.88f), true);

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
        for (int i = 0; i < Pages.Length; i++)
        {
            var setup = Pages[i];
            pageContents[i] = setup.Cards != null ? BuildCards(t, setup) : BuildFlowChart(t);
            pageContents[i].gameObject.SetActive(false);
        }

        // navigation
        prevButton = UIFactory.Button(t, "< Prev", new Vector2(-450, -340), new Vector2(240, 80), new Color(0.35f, 0.35f, 0.45f), Prev);
        UIFactory.Button(t, "Skip", new Vector2(0, -340), new Vector2(200, 70), new Color(0.3f, 0.28f, 0.36f), Close);
        var next = UIFactory.Button(t, "Next >", new Vector2(450, -340), new Vector2(240, 80), new Color(0.25f, 0.6f, 0.35f), Next);
        nextLabel = next.GetComponentInChildren<Text>();

        UIFactory.Label(t, "KeysHint", "← / → or A / D to flip pages · Enter = next · Esc = close", 22, new Color(0.6f, 0.6f, 0.7f),
            TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(1000, 30));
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

    // ---------------- Recipe flow chart ----------------

    private static readonly Color ChipMachine = new Color(0.22f, 0.45f, 0.72f);
    private static readonly Color ChipHand = new Color(0.45f, 0.33f, 0.68f);
    private static readonly Color ChipRack = new Color(0.18f, 0.55f, 0.55f);
    private static readonly Color ChipStain = new Color(0.72f, 0.47f, 0.18f);
    private static readonly Color ChipGood = new Color(0.22f, 0.58f, 0.32f);
    private static readonly Color ChipBad = new Color(0.75f, 0.25f, 0.25f);
    private static readonly Color ChipGray = new Color(0.35f, 0.35f, 0.42f);
    private static readonly Color ChipWarn = new Color(0.72f, 0.6f, 0.15f);

    private static Color StepColor(ProcessStep step)
    {
        switch (step)
        {
            case ProcessStep.MachineWash:
            case ProcessStep.MachineDry:
            case ProcessStep.DryClean: return ChipMachine;
            case ProcessStep.AirDry: return ChipRack;
            case ProcessStep.StainRemoval: return ChipStain;
            default: return ChipHand; // hand wash, iron, fold
        }
    }

    private static string StepLabel(ProcessStep step)
    {
        switch (step)
        {
            case ProcessStep.MachineWash: return "Washer";
            case ProcessStep.MachineDry: return "Dryer";
            case ProcessStep.DryClean: return "Dry Cleaner";
            case ProcessStep.AirDry: return "Clothesline";
            case ProcessStep.HandWash: return "Hand Wash";
            case ProcessStep.Iron: return "Iron";
            case ProcessStep.Fold: return "Pack";
            case ProcessStep.StainRemoval: return "Fix Bench";
        }
        return step.ToString();
    }

    private static void Chip(RectTransform parent, float x, float y, float w, float h, Color color, string text, int fontSize = 22)
    {
        var img = UIFactory.Panel(parent, "Chip", color, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
        UIFactory.Round(img, "ui_button");
        var label = UIFactory.Label(img.transform, "Text", text, fontSize, Color.white, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8, 0));
        label.lineSpacing = 0.9f;
    }

    private static void Arrow(RectTransform parent, float x, float y, float h, Color color)
    {
        UIFactory.Label(parent, "Arrow", "→", 34, color, TextAnchor.MiddleCenter,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(34, h));
    }

    private static void Caption(RectTransform parent, float x, float y, float w, string text, int size, Color color)
    {
        UIFactory.Label(parent, "Caption", text, size, color, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, 34));
    }

    /// <summary>
    /// Every cloth: (Fix Bench if stained) -> its procedure -> Deliver,
    /// then what happens when something goes wrong. Built from the real procedures in the cloth classes.
    /// </summary>
    private static RectTransform BuildFlowChart(Transform card)
    {
        var root = UIFactory.Rect(card, "FlowChart", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -155), new Vector2(1320, 570));

        const float chipW = 138f, chipH = 50f, arrowW = 34f, rowH = 64f;

        Caption(root, 0, 0, 1320, "<b>Normal flow</b>  (left → right, one step at a time)", 24, new Color(0.6f, 0.85f, 1f));

        // procedures come straight from the cloth classes, so the chart never goes out of date
        // (each cloth needs its own GameObject: a cloth adds its own SpriteRenderer)
        var temp = new GameObject("FlowChartTemp");
        T Make<T>() where T : ClothBase
        {
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(temp.transform, false);
            return go.AddComponent<T>();
        }
        var clothes = new ClothBase[] { Make<TShirt>(), Make<Shirt>(), Make<Sweater>(), Make<Suit>() };

        for (int r = 0; r < clothes.Length; r++)
        {
            var cloth = clothes[r];
            float y = -40f - r * rowH;
            var icon = UIFactory.Panel(root, "Icon", Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(0, y - 2), new Vector2(54, 54));
            icon.sprite = PixelArt.Get(PixelArt.ClothKey(cloth.Type));
            icon.preserveAspect = true;
            Caption(root, 60, y - 8, 120, $"<b>{cloth.DisplayName}</b>", 24, Color.white);

            float x = 180f;
            Chip(root, x, y, chipW, chipH, ChipStain, "Fix Bench\n<size=16>if stained</size>", 20);
            x += chipW;
            foreach (var step in cloth.GetProcedure())
            {
                Arrow(root, x, y, chipH, Color.white);
                x += arrowW;
                Chip(root, x, y, chipW, chipH, StepColor(step), StepLabel(step));
                x += chipW;
            }
            Arrow(root, x, y, chipH, Color.white);
            x += arrowW;
            Chip(root, x, y, chipW, chipH, ChipGood, $"Deliver\n<size=17>+${cloth.Profit}</size>", 21);
        }
        Destroy(temp);

        // ---- exceptions ----
        float ey = -40f - clothes.Length * rowH - 14f;
        Caption(root, 0, ey, 1320, "<b>When something goes wrong</b>  (the cloth is NOT thrown away)", 24, new Color(1f, 0.75f, 0.6f));

        var red = new Color(1f, 0.5f, 0.45f);
        var yellow = new Color(1f, 0.85f, 0.4f);
        float y1 = ey - 40f;
        Chip(root, 0, y1, 430, 64, ChipWarn,
            "Wrong station · washed with a stain\nmachine not emptied · iron burnt", 19);
        Arrow(root, 430, y1, 64, yellow);
        Chip(root, 464, y1, 190, 64, ChipWarn, "<b>-1★ + defect</b>\n<size=17>less pay</size>", 21);
        Arrow(root, 654, y1, 64, yellow);
        Chip(root, 688, y1, 200, 64, ChipStain, "Fix Bench\n<size=17>hold E</size>", 21);
        Arrow(root, 888, y1, 64, yellow);
        Chip(root, 922, y1, 260, 64, ChipGood, "Continue at the same step", 20);

        float y2 = y1 - 76f;
        Chip(root, 0, y2, 430, chipH, ChipBad, "Last star lost", 19);
        Arrow(root, 430, y2, chipH, red);
        Chip(root, 464, y2, 190, chipH, ChipBad, "<b>RUINED</b>", 21);
        Arrow(root, 654, y2, chipH, red);
        Chip(root, 688, y2, 200, chipH, ChipGray, "Pickup  <size=17>-1.5x comp.</size>", 19);

        float y3 = y2 - 62f;
        Chip(root, 0, y3, 430, chipH, ChipWarn, "Kid smears it", 20);
        Arrow(root, 430, y3, chipH, yellow);
        Chip(root, 464, y3, 190, chipH, ChipStain, "<b>STAINED</b>");
        Arrow(root, 654, y3, chipH, yellow);
        Chip(root, 688, y3, 200, chipH, ChipStain, "Fix Bench");
        Arrow(root, 888, y3, chipH, yellow);
        Chip(root, 922, y3, 260, chipH, ChipGray, "Restart from step 1", 20);

        return root;
    }

    private void ShowPage(int index)
    {
        pageContents[page].gameObject.SetActive(false);
        page = Mathf.Clamp(index, 0, Pages.Length - 1);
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

    private void Update()
    {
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
