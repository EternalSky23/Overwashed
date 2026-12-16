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

        var cover = UIFactory.Card(root, "Shift selection", new Color32(21, 34, 53, 255), Vector2.zero, new Vector2(1120, 820), false);
        var center = Vector2.one * 0.5f;
        var mark = UIFactory.Panel(cover.transform, "Washer", Color.white, center, center, center,
            new Vector2(0, 263), new Vector2(106, 106));
        mark.sprite = PixelArt.Get("washer");
        mark.preserveAspect = true;

        var title = UIFactory.Label(cover.transform, "Title", "OVERWASHED", 112, new Color32(214, 242, 250, 255), TextAnchor.MiddleCenter,
            center, center, center, new Vector2(0, 141), new Vector2(1060, 135));
        title.fontStyle = FontStyle.Bold;
        UIFactory.Label(cover.transform, "Subtitle", "A chaotic laundromat", 34, new Color32(182, 205, 224, 255), TextAnchor.MiddleCenter,
            center, center, center, new Vector2(0, 51), new Vector2(800, 48));

        UIFactory.Button(cover.transform, "START SHIFT", new Vector2(0, -77), new Vector2(472, 82), new Color32(32, 137, 113, 255), StartGame);
        UIFactory.Button(cover.transform, "TUTORIAL", new Vector2(-122, -179), new Vector2(224, 66), new Color32(51, 72, 102, 255), () => TutorialPanel.Open(false));
        UIFactory.Button(cover.transform, "QUIT", new Vector2(122, -179), new Vector2(224, 66), new Color32(51, 72, 102, 255), Quit);

        string[] iconKeys = { "event_nano", "event_basket", "event_foam", "event_blackout" };
        string[] eventNames = { "Nano Detergent", "Double-Deck Basket", "Foam Apocalypse", "Blackout" };
        for (int i = 0; i < eventNames.Length; i++)
        {
            float x = (i - (eventNames.Length - 1) * 0.5f) * 255f;
            var chip = UIFactory.Card(cover.transform, eventNames[i], new Color32(28, 45, 66, 255),
                new Vector2(x, -304), new Vector2(241, 64), false);
            var icon = UIFactory.Panel(chip.transform, "Event icon", Color.white, center, center, center,
                new Vector2(-92, 0), new Vector2(28, 28));
            icon.sprite = PixelArt.Get(iconKeys[i]);
            icon.preserveAspect = true;
            UIFactory.Label(chip.transform, "Event name", eventNames[i], 20, new Color32(190, 214, 233, 255), TextAnchor.MiddleLeft,
                center, center, center, new Vector2(19, 0), new Vector2(173, 44));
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
