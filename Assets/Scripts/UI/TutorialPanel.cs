using System;
using System.Collections.Generic;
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

    private class Page
    {
        public string Title;
        public string Body;
        public string[] Icons;
        public string[] IconCaptions;
        public bool FlowChart; // draw the cloth flow chart instead of icons + text
    }

    // Short tutorial (feedback: 精簡教學) - 5 pages, details are learned while playing.
    private static readonly List<Page> Pages = new List<Page>
    {
        new Page
        {
            Title = "Welcome to OVERWASHED!",
            Body = "Run a laundromat for one day (<b>about 4 minutes</b>). Wash every cloth the <b>right way</b> and hand it back before the customer loses patience.\n\n" +
                   "<b>WASD</b> move    <b>Space</b> pick up / put down / swap    <b>E</b> or <b>click</b> work (hold / mash)\n" +
                   "<b>Tab</b> order list    <b>B</b> shop    <b>Esc</b> pause",
            Icons = new[] { "player", "washer", "cloth_shirt_folded" },
            IconCaptions = new[] { "You", "Machines", "Happy customer" },
        },
        new Page
        {
            Title = "Front Desk & Workshop",
            Body = "Customers queue at the <b>Drop-off</b> counter in the FRONT DESK and ring the <b>bell</b> - <b>DING</b> means someone at a counter needs you. " +
                   "Press <b>E</b> there to take the order: the cloth stays on the counter and the customer leaves.\n" +
                   "The machines are in the <b>WORKSHOP</b> behind the <b>door</b>. The order card (top right, <b>Tab</b> = full list) shows when the customer <b>comes back</b>. " +
                   "Every cloth leaves the workshop through the <b>Pack</b> station (by the door). Put the bagged cloth on the <b>Pickup</b> counter (right) to get paid - customers back too early queue there.",
            Icons = new[] { "counter_h", "counter_pickup", "door" },
            IconCaptions = new[] { "Drop-off", "Pickup", "Workshop" },
        },
        new Page
        {
            Title = "Recipes",
            FlowChart = true,
        },
        new Page
        {
            Title = "Mistakes, Stars & Repair",
            Body = "Every cloth has <color=#FFD040>★★★</color>. A mistake (wrong station, stain not removed, machine not emptied, iron burnt) " +
                   "costs <b>one star</b> and a <b>defect</b>.\n" +
                   "Fix it at the <b>Fix Bench</b> (hold E: it picks the right tool - spray & brush, sponge, needle, steamer or dye), then <b>continue where you were</b>. " +
                   "Fewer stars = less money. Lose all three and the cloth is <b>ruined</b>.\n" +
                   "Everything is bagged at the <b>Pack</b> station: done = folded into a <color=#5FC070>green</color> bag. Nothing is thrown away: " +
                   "a ruined cloth is just bagged (quick) in a <color=#E06060>red</color> bag (customer paid <b>1.5x</b>). Can't finish one? " +
                   "Hold E on it at Pack to bag it unfinished in a <color=#E0B040>yellow</color> bag (<b>0.5x</b> refund).\n" +
                   "Not ready when the customer comes back? They wait, but pay only half (a quarter once furious).",
            Icons = new[] { "star", "defect", "fixbench", "bag_ruined" },
            IconCaptions = new[] { "Stars", "Defect", "Fix Bench", "Red bag: ruined" },
        },
        new Page
        {
            Title = "Events, Shop & Staff",
            Body = "Don't leave clothes in a finished machine: in a washer they go <b>moldy</b>, a dryer <b>smokes</b> and then " +
                   "<b>catches fire</b> - grab the <b>extinguisher</b> (left wall) and hold E at the fire.\n" +
                   "Watch out for a <b>kid</b> (shoo with Space) and impatient <b>VIPs</b> who pay double. Upgrade kits make a machine 2x faster.\n\n" +
                   "Press <b>B</b> to spend your money: hire a <b>Runner</b> or <b>Folder</b>, upgrade machines, buy a washer or a coffee corner.",
            Icons = new[] { "kid", "extinguisher", "vip", "assistant" },
            IconCaptions = new[] { "Kid", "Extinguisher", "VIP", "Staff" },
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
    private Text bodyText;
    private Text pageText;
    private Text nextLabel;
    private Button prevButton;
    private readonly List<Image> iconImages = new List<Image>();
    private readonly List<Text> iconCaptions = new List<Text>();
    private RectTransform iconRow;
    private RectTransform flowChart;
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

        var card = UIFactory.Panel(root, "Card", new Color(0.16f, 0.14f, 0.24f, 0.98f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 860), true);
        UIFactory.Round(card);
        var t = card.transform;

        // header strip
        UIFactory.Panel(t, "Header", new Color(0.35f, 0.6f, 0.85f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            Vector2.zero, new Vector2(0, 12));

        UIFactory.Label(t, "Tag", "TUTORIAL", 26, new Color(0.6f, 0.85f, 1f), TextAnchor.UpperLeft,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -34), new Vector2(400, 40));
        pageText = UIFactory.Label(t, "Page", "", 26, new Color(0.75f, 0.75f, 0.85f), TextAnchor.UpperRight,
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -34), new Vector2(300, 40));
        titleText = UIFactory.Label(t, "Title", "", 64, new Color(1f, 0.9f, 0.45f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(1300, 90));

        iconRow = UIFactory.Rect(t, "Icons", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -175), new Vector2(1300, 170));
        for (int i = 0; i < 4; i++)
        {
            var img = UIFactory.Panel(iconRow, "Icon" + i, Color.white, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                Vector2.zero, new Vector2(120, 120));
            img.preserveAspect = true;
            iconImages.Add(img);
            var cap = UIFactory.Label(iconRow, "Caption" + i, "", 24, new Color(0.85f, 0.88f, 1f), TextAnchor.UpperCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(240, 36));
            iconCaptions.Add(cap);
        }

        bodyText = UIFactory.Label(t, "Body", "", 34, Color.white, TextAnchor.UpperLeft,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -365), new Vector2(1240, 335));
        bodyText.lineSpacing = 1.05f;
        // shrink long pages so text never runs under the buttons
        bodyText.verticalOverflow = VerticalWrapMode.Truncate;
        bodyText.resizeTextForBestFit = true;
        bodyText.resizeTextMinSize = 20;
        bodyText.resizeTextMaxSize = 34;

        flowChart = BuildFlowChart(t);
        flowChart.gameObject.SetActive(false);

        // navigation
        prevButton = UIFactory.Button(t, "< Prev", new Vector2(-450, -340), new Vector2(240, 80), new Color(0.35f, 0.35f, 0.45f), Prev);
        UIFactory.Button(t, "Skip", new Vector2(0, -340), new Vector2(200, 70), new Color(0.3f, 0.28f, 0.36f), Close);
        var next = UIFactory.Button(t, "Next >", new Vector2(450, -340), new Vector2(240, 80), new Color(0.25f, 0.6f, 0.35f), Next);
        nextLabel = next.GetComponentInChildren<Text>();

        UIFactory.Label(t, "KeysHint", "← / → or A / D to flip pages · Enter = next · Esc = close", 22, new Color(0.6f, 0.6f, 0.7f),
            TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(1000, 30));
    }

    // ---------------- Flow chart (last page) ----------------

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
            case ProcessStep.AirDry: return "Drying Rack";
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
        page = Mathf.Clamp(index, 0, Pages.Count - 1);
        var p = Pages[page];
        titleText.text = p.Title;
        bodyText.text = p.Body ?? "";
        flowChart.gameObject.SetActive(p.FlowChart);
        iconRow.gameObject.SetActive(!p.FlowChart);
        bodyText.gameObject.SetActive(!p.FlowChart);
        pageText.text = $"{page + 1} / {Pages.Count}";
        prevButton.gameObject.SetActive(page > 0);
        nextLabel.text = page == Pages.Count - 1 ? "Let's go!" : "Next >";

        int count = p.Icons != null ? p.Icons.Length : 0;
        float spacing = 280f;
        float start = -(count - 1) * spacing * 0.5f;
        for (int i = 0; i < iconImages.Count; i++)
        {
            bool on = i < count;
            iconImages[i].gameObject.SetActive(on);
            iconCaptions[i].gameObject.SetActive(on);
            if (!on) continue;
            iconImages[i].sprite = PixelArt.Get(p.Icons[i]);
            iconImages[i].rectTransform.anchoredPosition = new Vector2(start + i * spacing, 0);
            iconCaptions[i].text = p.IconCaptions != null && i < p.IconCaptions.Length ? p.IconCaptions[i] : "";
            iconCaptions[i].rectTransform.anchoredPosition = new Vector2(start + i * spacing, -128);
        }
    }

    public void NextPage() => Next();
    public int PageCount => Pages.Count;

    private void Next()
    {
        if (page >= Pages.Count - 1) Close();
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
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
