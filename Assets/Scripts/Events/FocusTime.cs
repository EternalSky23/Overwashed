using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Random good event: the boss gets so focused that time stops around them for a few seconds. The world turns
/// grey; machines, order timers, waiting customers, the shop clock, fires, the drying rack, customers, kids and
/// the helper all stand still - only the players move, but very slowly (as if wading through mud). A chance to set
/// things straight before everything starts again.
/// </summary>
public class FocusTime : MonoBehaviour
{
    public static FocusTime Instance { get; private set; }
    /// <summary>Time stands still (everything but the players).</summary>
    public static bool Active => Instance != null && Instance.active;
    /// <summary>The players' speed while it lasts.</summary>
    public static float PlayerSpeed => Active ? GameData.Balance.focusPlayerSpeed : 1f;

    private bool active;
    private float endsAt;
    private float grey;            // 0 colour .. 1 black and white
    private Volume volume;
    private ColorAdjustments colour;
    private readonly List<WorldText> counters = new List<WorldText>();

    public static FocusTime Create()
    {
        var go = new GameObject("FocusTime");
        var f = go.AddComponent<FocusTime>();
        Instance = f;
        // a global post-processing volume that takes the colour out of the world (the HUD stays in colour)
        f.volume = go.AddComponent<Volume>();
        f.volume.isGlobal = true;
        f.volume.priority = 10f;
        f.volume.weight = 0f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        f.colour = profile.Add<ColorAdjustments>(true);
        f.colour.saturation.Override(-100f);
        f.colour.contrast.Override(10f);
        f.volume.sharedProfile = profile;
        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }
        return f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public float SecondsLeft => active ? Mathf.Max(0f, endsAt - Time.time) : 0f;

    /// <summary>Time stops. False when it already has.</summary>
    public bool Begin()
    {
        if (active) return false;
        active = true;
        endsAt = Time.time + GameData.Balance.focusTime;
        AudioManager.Play(AudioManager.Sfx.Upgrade, 0.9f, 0.6f);
        HUD.Banner("FOCUS TIME!", new Color(0.85f, 0.9f, 1f));
        HUD.Toast($"Focus time! Everything stops for {Mathf.RoundToInt(GameData.Balance.focusTime)}s - except you (slowly). Set things straight!", HUD.Good);
        foreach (var p in PlayerController.All)
        {
            if (p == null) continue;
            var t = WorldText.Create(p.transform, new Vector2(0f, 1.25f), "", 0.26f, new Color(0.85f, 0.9f, 1f), 60);
            counters.Add(t);
        }
        return true;
    }

    /// <summary>Time runs again.</summary>
    public void End()
    {
        if (!active) return;
        active = false;
        foreach (var t in counters) if (t != null) Destroy(t.gameObject);
        counters.Clear();
        AudioManager.Play(AudioManager.Sfx.MachineStart, 0.7f, 1.3f);
        HUD.Toast("Time runs again!", HUD.Info);
    }

    private void Update()
    {
        if (active)
        {
            float left = endsAt - Time.time;
            foreach (var t in counters) if (t != null) t.SetText($"FOCUS {Mathf.CeilToInt(Mathf.Max(0f, left))}");
            if (left <= 0f || GameManager.Instance == null || !GameManager.Instance.IsRunning) End();
        }
        // fades in fast, back to colour a bit slower
        grey = Mathf.MoveTowards(grey, active ? 1f : 0f, Time.deltaTime * (active ? 4f : 2f));
        volume.weight = grey;
    }
}
