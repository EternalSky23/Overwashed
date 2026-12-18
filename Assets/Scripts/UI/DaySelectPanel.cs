using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu: pick a day. Five cards with what is new that day and its best stars; a day opens when the day before
/// has at least one star. Click a card (or Enter for the suggested one), then pick 1 or 2 players; Esc goes back.
/// </summary>
public class DaySelectPanel : MonoBehaviour
{
    public static bool IsOpen => current != null;
    private static DaySelectPanel current;

    private int selected;
    private Image[] frames;
    private HoverGrow[] grows;
    private int openedFrame;

    private Transform canvasRoot;
    private static int lastPlayers = 1; // the last choice is highlighted next time
    private GameObject chooser;      // after a day is picked: 1 or 2 players
    private Image[] choiceFrames;
    private HoverGrow[] choiceGrows;
    private int choice, chosenDay, chooserFrame;

    /// <summary>The cards show the 1-player goals and bests; the player count is picked after the day.</summary>
    public static DaySelectPanel OpenFresh(Transform canvas)
    {
        GameData.Players = 1;
        return Open(canvas);
    }

    public static DaySelectPanel Open(Transform canvas)
    {
        var dim = UIFactory.Stretch(canvas, "DaySelect", new Color(0.08f, 0.07f, 0.12f, 0.98f), true);
        var p = dim.gameObject.AddComponent<DaySelectPanel>();
        p.openedFrame = Time.frameCount;
        p.canvasRoot = canvas;
        p.Build(dim.transform);
        current = p;
        return p;
    }

    private void OnDestroy() { if (current == this) current = null; }

    private void Build(Transform root)
    {
        int n = GameData.DayCount;
        selected = DayProgress.Suggested(n);
        UIFactory.Label(root, "Title", "CHOOSE A DAY", 90, new Color(0.6f, 0.85f, 1f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 400), new Vector2(1400, 120));
        int total = 0;
        for (int i = 0; i < n; i++) total += DayProgress.Stars(i);
        UIFactory.Label(root, "Total", $"<color=#FFD040>★</color> {total} / {n * 3}", 40, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 318), new Vector2(600, 60));

        // the days, then the endless mode
        frames = new Image[n + 1];
        grows = new HoverGrow[n + 1];
        const float w = 292f, gap = 18f;
        float x0 = -n * (w + gap) / 2f;
        for (int i = 0; i <= n; i++) BuildCard(root, i, new Vector2(x0 + i * (w + gap), 0f), new Vector2(w, 530f));

        UIFactory.Button(root, "BACK", new Vector2(0, -400), new Vector2(300, 90), new Color(0.55f, 0.3f, 0.3f), Close);
        Highlight();
    }

    private static bool IsEndless(int i) => i >= GameData.DayCount;
    private static bool CanPlay(int i) => IsEndless(i) ? DayProgress.EndlessUnlocked(GameData.DayCount) : DayProgress.IsUnlocked(i);

    private void BuildCard(Transform root, int i, Vector2 pos, Vector2 size)
    {
        if (IsEndless(i)) { BuildEndlessCard(root, i, pos, size); return; }
        var day = GameData.Balance.days[i];
        bool open = DayProgress.IsUnlocked(i);
        int stars = DayProgress.Stars(i);
        var card = UIFactory.Card(root, "Day" + i, open ? new Color(0.98f, 0.95f, 0.88f, 1f) : new Color(0.35f, 0.33f, 0.42f, 1f), pos, size);
        var dark = new Color(0.15f, 0.12f, 0.2f);
        var t = card.transform;
        UIFactory.Label(t, "Num", $"DAY {i + 1}", 52, open ? dark : new Color(0.7f, 0.7f, 0.78f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(size.x - 20, 64)).GetComponent<Shadow>().enabled = false;
        var title = UIFactory.Label(t, "Title", day.title, 26, open ? new Color(0.25f, 0.45f, 0.75f) : new Color(0.65f, 0.65f, 0.72f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(size.x - 20, 44));
        title.GetComponent<Shadow>().enabled = false;
        // best stars
        for (int s = 0; s < 3; s++)
        {
            var st = UIFactory.Panel(t, "Star" + s, s < stars ? Color.white : new Color(0.3f, 0.28f, 0.36f, open ? 0.45f : 0.6f),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2((s - 1) * 70, -168), new Vector2(60, 60));
            st.sprite = PixelArt.Get("star_big");
            st.preserveAspect = true;
        }
        string body = open
            ? $"{day.intro}\n\n<color=#806A40>★ ${day.OneStar}   ★★ ${day.TwoStars}\n★★★ ${day.ThreeStars}</color>"
            : $"Locked\n\nGet a <color=#FFD040>★</color> on Day {i} to open it.";
        var txt = UIFactory.Label(t, "Body", body, 21, open ? new Color(0.3f, 0.28f, 0.35f) : new Color(0.8f, 0.8f, 0.86f), TextAnchor.UpperCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(size.x - 30, 250));
        txt.GetComponent<Shadow>().enabled = !open;
        if (open) BestLine(t, size, DayProgress.HasBest(i) ? $"Best ${DayProgress.BestMoney(i)}" : "No best yet", DayProgress.HasBest(i), DayProgress.BestName(i));

        FinishCard(card, t, i);
    }

    /// <summary>The best result at the foot of a card, in a dark band so it stands out.</summary>
    private static void BestLine(Transform t, Vector2 size, string text, bool has, string who = "")
    {
        bool named = has && !string.IsNullOrEmpty(who);
        if (named) text += $"\n<size=20><color=#D8CFF0>by {who}</color></size>"; // who holds the record
        var band = UIFactory.Panel(t, "BestBand", has ? new Color(0.2f, 0.17f, 0.28f, 1f) : new Color(0.2f, 0.17f, 0.28f, 0.35f),
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(size.x - 28, named ? 78 : 52));
        band.raycastTarget = false;
        var l = UIFactory.Label(band.transform, "Best", text, has ? 30 : 22, has ? new Color(1f, 0.85f, 0.3f) : new Color(0.45f, 0.42f, 0.5f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        l.GetComponent<Shadow>().enabled = has;
    }

    /// <summary>The endless mode: opens with a star on the last day; shows the longest run and the most money.</summary>
    private void BuildEndlessCard(Transform root, int i, Vector2 pos, Vector2 size)
    {
        int n = GameData.DayCount;
        bool open = DayProgress.EndlessUnlocked(n);
        var card = UIFactory.Card(root, "Endless", open ? new Color(0.86f, 0.92f, 1f, 1f) : new Color(0.35f, 0.33f, 0.42f, 1f), pos, size);
        var t = card.transform;
        var dark = new Color(0.12f, 0.15f, 0.28f);
        UIFactory.Label(t, "Num", "ENDLESS", 46, open ? dark : new Color(0.7f, 0.7f, 0.78f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(size.x - 20, 60)).GetComponent<Shadow>().enabled = false;
        UIFactory.Label(t, "Title", "No closing time", 26, open ? new Color(0.75f, 0.3f, 0.3f) : new Color(0.65f, 0.65f, 0.72f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(size.x - 20, 44)).GetComponent<Shadow>().enabled = false;
        // five strike marks where the days have their stars
        int limit = GameData.Balance.endless != null ? GameData.Balance.endless.strikes : 5;
        UIFactory.Label(t, "Strikes", new string('✖', limit), 44, open ? new Color(0.8f, 0.35f, 0.3f) : new Color(0.3f, 0.28f, 0.36f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -168), new Vector2(size.x - 20, 60)).GetComponent<Shadow>().enabled = false;
        bool has = DayProgress.HasBest(i);
        string body = open
            ? "5 mistakes and\nthe shop closes."
            : $"Locked\n\nGet a <color=#FFD040>★</color> on Day {n} to open it.";
        var txt = UIFactory.Label(t, "Body", body, 21, open ? new Color(0.25f, 0.28f, 0.38f) : new Color(0.8f, 0.8f, 0.86f), TextAnchor.UpperCenter,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(size.x - 30, 250));
        txt.GetComponent<Shadow>().enabled = !open;
        if (open) BestLine(t, size, has ? $"{GameManager.FormatTime(DayProgress.BestTime(i))}  ${DayProgress.BestMoney(i)}" : "No best yet", has, DayProgress.BestName(i));
        FinishCard(card, t, i);
    }

    private void FinishCard(Image card, Transform t, int i)
    {
        // the highlight frame and the click
        var frame = UIFactory.Panel(t, "Frame", new Color(1f, 0.85f, 0.3f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f));
        frame.sprite = PixelArt.Get("ui_select_frame");
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 1.4f;
        frame.fillCenter = false;
        frame.raycastTarget = false;
        frames[i] = frame;
        var btn = card.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        int idx = i;
        btn.onClick.AddListener(() =>
        {
            AudioManager.Play(AudioManager.Sfx.Click, 0.7f);
            if (!CanPlay(idx)) { selected = idx; Highlight(); return; }
            AskPlayers(idx);
        });
        var grow = card.gameObject.AddComponent<HoverGrow>();
        grow.OnHover = () => { if (chooser == null) { selected = idx; Highlight(); } }; // the mouse and the arrow keys move the same frame
        grows[i] = grow;
    }

    private void Highlight()
    {
        for (int i = 0; i < frames.Length; i++) { frames[i].enabled = i == selected; grows[i].Selected = i == selected; }
    }

    private void Update()
    {
        if (frames == null || Time.frameCount == openedFrame) return; // the key that opened it
        if (chooser != null) { ChooserKeys(); return; }
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) { selected = Mathf.Max(0, selected - 1); Highlight(); }
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) { selected = Mathf.Min(frames.Length - 1, selected + 1); Highlight(); }
        if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) && CanPlay(selected)) AskPlayers(selected);
    }

    /// <summary>Screenshots: point at a day without playing it.</summary>
    public void Select(int i) { selected = Mathf.Clamp(i, 0, frames.Length - 1); Highlight(); }

    /// <summary>1 player &lt;-&gt; 2 players: the panel is built again (star goals change).</summary>
    public void TogglePlayers()
    {
        GameData.Players = GameData.Players > 1 ? 1 : 2;
        int keep = selected;
        var root = canvasRoot;
        Destroy(gameObject);
        var p = Open(root);
        p.Select(keep);
    }

    // ---------------- after picking a day: 1 or 2 players ----------------

    private void AskPlayers(int day)
    {
        chosenDay = day;
        choice = lastPlayers > 1 ? 1 : 0;
        chooserFrame = Time.frameCount;
        var mid = new Vector2(0.5f, 0.5f);
        var dim = UIFactory.Stretch(transform, "Players", new Color(0.04f, 0.03f, 0.08f, 0.85f), true);
        chooser = dim.gameObject;
        var box = UIFactory.Card(dim.transform, "Box", new Color32(22, 35, 53, 255), Vector2.zero, new Vector2(900, 560));
        string dayName = IsEndless(day) ? "ENDLESS" : $"DAY {day + 1}";
        UIFactory.Label(box.transform, "Day", dayName, 64, new Color(0.6f, 0.85f, 1f), TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, 210), new Vector2(800, 80));
        choiceFrames = new Image[2];
        choiceGrows = new HoverGrow[2];
        for (int k = 0; k < 2; k++)
        {
            int players = k + 1;
            var opt = UIFactory.Card(box.transform, players + "P", k == 0 ? new Color(0.3f, 0.45f, 0.7f) : new Color(0.75f, 0.45f, 0.3f),
                new Vector2(k == 0 ? -190 : 190, -10), new Vector2(320, 300));
            // one or two little workers
            for (int m = 0; m < players; m++)
            {
                var guy = UIFactory.Panel(opt.transform, "Player", m == 0 ? Color.white : new Color(1f, 0.82f, 0.75f), mid, mid, mid,
                    new Vector2(players == 1 ? 0 : (m == 0 ? -48 : 48), 40), new Vector2(110, 130));
                guy.sprite = PixelArt.Icon("player");
                guy.preserveAspect = true;
                guy.raycastTarget = false;
            }
            UIFactory.Label(opt.transform, "Name", players == 1 ? "1 PLAYER" : "2 PLAYERS", 40, Color.white, TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, -80), new Vector2(300, 50)).fontStyle = FontStyle.Bold;
            var frame = UIFactory.Panel(opt.transform, "Frame", new Color(1f, 0.85f, 0.3f), Vector2.zero, Vector2.one, mid, Vector2.zero, new Vector2(14f, 14f));
            frame.sprite = PixelArt.Get("ui_select_frame");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.4f;
            frame.fillCenter = false;
            frame.raycastTarget = false;
            choiceFrames[k] = frame;
            var btn = opt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { AudioManager.Play(AudioManager.Sfx.Click, 0.7f); StartWith(players); });
            var g = opt.gameObject.AddComponent<HoverGrow>();
            int kk = k;
            g.OnHover = () => { choice = kk; ShowChoice(); };
            choiceGrows[k] = g;
        }
        UIFactory.Button(box.transform, "BACK", new Vector2(0, -225), new Vector2(240, 70), new Color(0.55f, 0.3f, 0.3f), CloseChooser);
        ShowChoice();
    }

    private void ShowChoice() { for (int k = 0; k < 2; k++) { choiceFrames[k].enabled = k == choice; choiceGrows[k].Selected = k == choice; } }

    private void ChooserKeys()
    {
        if (Time.frameCount == chooserFrame) return; // the key that picked the day
        if (Input.GetKeyDown(KeyCode.Escape)) { CloseChooser(); return; }
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { StartWith(1); return; }
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { StartWith(2); return; }
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) { choice = 0; ShowChoice(); }
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) { choice = 1; ShowChoice(); }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) StartWith(choice + 1);
    }

    private void CloseChooser() { if (chooser != null) Destroy(chooser); chooser = null; }

    private void StartWith(int players)
    {
        GameData.Players = lastPlayers = players;
        Play(chosenDay);
    }

    private void Play(int day)
    {
        GameData.Endless = IsEndless(day);
        GameData.DayIndex = Mathf.Min(day, GameData.DayCount - 1);
        GameData.FreePlay = false;
        SceneManager.LoadScene("MainGame");
    }

    public void Close()
    {
        if (current == this) current = null;
        Destroy(gameObject);
    }
}
