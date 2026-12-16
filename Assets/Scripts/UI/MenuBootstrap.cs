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
            cam.backgroundColor = new Color(0.14f, 0.12f, 0.2f);
        }

        AudioManager.PlayBgm(AudioManager.Bgm.Menu);

        var canvas = UIFactory.CreateCanvas("Menu Canvas");
        var root = canvas.transform;
        menuRoot = root;
        Instance = this;
        UIFactory.Stretch(root, "Bg", new Color(0.14f, 0.12f, 0.2f), false);

        // decorative clothes
        string[] keys = { "cloth_tshirt", "cloth_shirt", "cloth_sweater", "cloth_suit", "washer", "dryer" };
        for (int i = 0; i < keys.Length; i++)
        {
            var img = UIFactory.Panel(root, "Deco" + i, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-500 + i * 200, 250), new Vector2(110, 110));
            img.sprite = PixelArt.Get(keys[i]);
            img.preserveAspect = true;
        }

        UIFactory.Label(root, "Title", "OVERWASHED", 150, new Color(0.6f, 0.85f, 1f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 410), new Vector2(1400, 180));
        UIFactory.Label(root, "Subtitle", "A chaotic laundromat — wash it right, wash it fast!", 40, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(1400, 60));

        var how = UIFactory.Card(root, "HowToCard", new Color(1f, 1f, 1f, 0.06f), new Vector2(0, -110), new Vector2(1560, 470), false);
        UIFactory.Label(how.transform, "HowTo",
            "<b>How to play</b>\n" +
            "Customers drop clothes at the <b>Front Desk</b>. Take them through the door to the <b>Workshop</b>, process each one in the right order and bring it back.\n" +
            "Mistakes cost a <color=#FFD040>★</color> - fix the defect at the <b>Fix Bench</b> and carry on. Spend your money in the <b>shop (B)</b>.\n\n" +
            HUD.RecipeText() + "\n\n" +
            "<b>WASD</b> move  |  <b>Space</b> pick up / put down / swap  |  <b>E / Click</b> work  |  <b>Tab</b> orders  |  <b>B</b> shop  |  <b>Esc</b> pause",
            28, new Color(0.88f, 0.9f, 1f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-60, -30));

        UIFactory.Button(root, "START", new Vector2(-380, -420), new Vector2(320, 100), new Color(0.25f, 0.6f, 0.35f), StartGame);
        UIFactory.Button(root, "TUTORIAL", new Vector2(0, -420), new Vector2(320, 100), new Color(0.3f, 0.45f, 0.7f), () => TutorialPanel.Open(false));
        UIFactory.Button(root, "QUIT", new Vector2(380, -420), new Vector2(320, 100), new Color(0.55f, 0.3f, 0.3f), Quit);

        if (DebugTools.HasArg("-autoshot") || DebugTools.HasArg("-playtest") || DebugTools.HasArg("-selftest") || DebugTools.HasArg("-dayshot"))
            DayProgress.KeyPrefix = "overwashed_test_day"; // never touch the player's saved stars
        if (DebugTools.HasArg("-autoshot")) gameObject.AddComponent<DebugTools>().StartMenuShots();
        if (DebugTools.HasArg("-playtest") || DebugTools.HasArg("-selftest") || DebugTools.HasArg("-dayshot"))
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
