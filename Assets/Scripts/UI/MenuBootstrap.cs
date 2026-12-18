using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds the main menu UI in code.</summary>
public class MenuBootstrap : MonoBehaviour
{
    private void Awake()
    {
        Time.timeScale = 1f;
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(14, 23, 38, 255);
        }

        AudioManager.PlayBgm(AudioManager.Bgm.Menu);

        var canvas = UIFactory.CreateCanvas("Menu Canvas");
        var root = canvas.transform;
        menuRoot = root;
        Instance = this;
        UIFactory.Stretch(root, "Bg", new Color32(14, 23, 38, 255), false);

        var cover = UIFactory.Card(root, "Shift selection", new Color32(21, 34, 53, 255), Vector2.zero, new Vector2(1500, 860), false);
        var center = Vector2.one * 0.5f;
        var mark = UIFactory.Panel(cover.transform, "Washer", Color.white, center, center, center,
            new Vector2(0, 282), new Vector2(112, 112));
        mark.sprite = PixelArt.Get("washer");
        mark.preserveAspect = true;

        var title = UIFactory.Label(cover.transform, "Title", "OVERWASHED", 118, new Color32(214, 242, 250, 255), TextAnchor.MiddleCenter,
            center, center, center, new Vector2(0, 150), new Vector2(1200, 150));
        title.fontStyle = FontStyle.Bold;
        UIFactory.Label(cover.transform, "Subtitle", "A chaotic laundromat", 34, new Color32(182, 205, 224, 255), TextAnchor.MiddleCenter,
            center, center, center, new Vector2(0, 60), new Vector2(800, 48));

        UIFactory.Button(cover.transform, "START SHIFT", new Vector2(0, -45), new Vector2(492, 82), new Color32(32, 137, 113, 255), StartGame);
        UIFactory.Button(cover.transform, "TUTORIAL", new Vector2(-124, -126), new Vector2(244, 68), new Color32(51, 72, 102, 255), () => TutorialPanel.Open(false));
        UIFactory.Button(cover.transform, "QUIT", new Vector2(124, -126), new Vector2(244, 68), new Color32(51, 72, 102, 255), Quit);

        // every random event, in the order the days bring them in (3 rows of 4)
        var events = EventInfo.All;
        const int perRow = 4;
        for (int i = 0; i < events.Length; i++)
        {
            int col = i % perRow, row = i / perRow;
            float x = (col - (perRow - 1) * 0.5f) * 299f;
            float y = -219f - row * 71f;
            var chip = UIFactory.Card(cover.transform, events[i].Name, new Color32(28, 45, 66, 255),
                new Vector2(x, y), new Vector2(287, 65), false);
            var icon = UIFactory.Panel(chip.transform, "Event icon", Color.white, center, center, center,
                new Vector2(-109, 0), new Vector2(28, 28));
            icon.sprite = PixelArt.Get(events[i].Icon);
            icon.preserveAspect = true;
            UIFactory.Label(chip.transform, "Event name", events[i].Name, 21, new Color32(190, 214, 233, 255), TextAnchor.MiddleLeft,
                center, center, center, new Vector2(35, 0), new Vector2(215, 58));
        }

        bool eventTest = DebugTools.HasArg("-eventtest");
        if (eventTest || DebugTools.HasArg("-autoshot") || DebugTools.HasArg("-playtest") || DebugTools.HasArg("-selftest") || DebugTools.HasArg("-dayshot"))
            DayProgress.KeyPrefix = "overwashed_test_day"; // never touch the player's saved stars
        if (DebugTools.HasArg("-autoshot")) gameObject.AddComponent<DebugTools>().StartMenuShots();
        if (eventTest || DebugTools.HasArg("-playtest") || DebugTools.HasArg("-selftest") || DebugTools.HasArg("-dayshot"))
        {
            Application.runInBackground = true;
            SceneManager.LoadScene("MainGame");
        }
    }

    private Transform menuRoot;

    public static MenuBootstrap Instance { get; private set; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Screenshots: the day select over this menu.</summary>
    public DaySelectPanel OpenDays() => DaySelectPanel.Open(menuRoot);

    private void Update()
    {
        if (TutorialPanel.IsOpen || DaySelectPanel.IsOpen) return; // Enter / Space belong to the open panel
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) StartGame();
    }

    /// <summary>START: choose the day to play.</summary>
    private void StartGame()
    {
        if (DaySelectPanel.IsOpen) return;
        DaySelectPanel.Open(menuRoot);
    }

    private void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
