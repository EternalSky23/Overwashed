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
        MenuBackdrop.Create(root); // soap bubbles rising, clothes tumbling by

        var cover = UIFactory.Card(root, "Shift selection", new Color32(21, 34, 53, 255), Vector2.zero, new Vector2(1500, 900), false);
        var center = Vector2.one * 0.5f;
        var mark = UIFactory.Panel(cover.transform, "Washer", Color.white, center, center, center,
            new Vector2(0, 270), new Vector2(150, 150));
        mark.sprite = PixelArt.Get("washer");
        mark.preserveAspect = true;
        var spin = ThirdPartyArt.TryGetAnim("washer"); // the drum turning
        UIFrames.On(mark, spin, 8f, 0f);

        UIWaveTitle.Create((RectTransform)cover.transform, "OVERWASHED", 150, new Color32(214, 242, 250, 255), new Vector2(0, 95));
        var subtitle = UIFactory.Label(cover.transform, "Subtitle", "A chaotic laundromat", 42, new Color32(182, 205, 224, 255), TextAnchor.MiddleCenter,
            center, center, center, new Vector2(0, -15), new Vector2(900, 60));

        UIFactory.Button(cover.transform, "START", new Vector2(0, -155), new Vector2(560, 100), new Color32(32, 137, 113, 255), StartGame);
        UIFactory.Button(cover.transform, "TUTORIAL", new Vector2(-145, -290), new Vector2(270, 80), new Color32(51, 72, 102, 255), () => TutorialPanel.Open(false));
        UIFactory.Button(cover.transform, "QUIT", new Vector2(145, -290), new Vector2(270, 80), new Color32(51, 72, 102, 255), Quit);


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
    public DaySelectPanel OpenDays() => DaySelectPanel.OpenFresh(menuRoot);

    private void Update()
    {
        if (TutorialPanel.IsOpen || DaySelectPanel.IsOpen) return; // Enter / Space belong to the open panel
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) StartGame();
    }

    /// <summary>START: choose the day to play.</summary>
    private void StartGame()
    {
        if (DaySelectPanel.IsOpen) return;
        DaySelectPanel.OpenFresh(menuRoot);
    }

    private void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
