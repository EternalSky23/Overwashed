using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Random event "Psychedelic Lavender": a customer's lavender blanket fills the shop with a strange scent and the
/// players' brains run in mirror mode for a few seconds - up is down, left is right. The world turns purple and
/// gently sways, lavender petals drift around the players and "???" floats over their heads.
/// </summary>
public class LavenderHaze : MonoBehaviour
{
    public static LavenderHaze Instance { get; private set; }
    /// <summary>The controls are reversed right now.</summary>
    public static bool Active => Instance != null && Instance.active;

    /// <summary>What the movement keys do: reversed while the haze lasts.</summary>
    public static Vector2 Apply(Vector2 move) => Active ? -move : move;

    private bool active;
    private float endsAt, haze, petalIn;
    private Volume volume;
    private ColorAdjustments colour;
    private readonly List<WorldText> marks = new List<WorldText>();

    public static LavenderHaze Create()
    {
        var go = new GameObject("LavenderHaze");
        var h = go.AddComponent<LavenderHaze>();
        Instance = h;
        // a global post-processing volume: everything tinted lavender, colours shifting a little (HUD untouched)
        h.volume = go.AddComponent<Volume>();
        h.volume.isGlobal = true;
        h.volume.priority = 9f;
        h.volume.weight = 0f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        h.colour = profile.Add<ColorAdjustments>(true);
        h.colour.colorFilter.Override(new Color(0.88f, 0.72f, 1f));
        h.colour.saturation.Override(25f);
        h.colour.hueShift.Override(0f);
        h.volume.sharedProfile = profile;
        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }
        return h;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        var cam = Camera.main;
        if (cam != null) cam.transform.rotation = Quaternion.identity;
    }

    public float SecondsLeft => active ? Mathf.Max(0f, endsAt - Time.time) : 0f;

    public bool Begin()
    {
        if (active) return false;
        active = true;
        endsAt = Time.time + GameData.Balance.lavenderTime;
        AudioManager.Play(AudioManager.Sfx.Kit, 0.9f, 0.55f);
        HUD.Banner("LAVENDER HAZE!", new Color(0.8f, 0.6f, 1f));
        HUD.Toast("A strange lavender scent... your brain runs in mirror mode: the controls are reversed!", HUD.Warn);
        foreach (var p in PlayerController.All)
        {
            if (p == null) continue;
            marks.Add(WorldText.Create(p.transform, new Vector2(0f, 1.25f), "???", 0.3f, new Color(0.85f, 0.65f, 1f), 60));
            Fx.Burst(p.transform.position + Vector3.up * 0.5f, new Color(0.75f, 0.55f, 1f), 14, 2f);
        }
        return true;
    }

    public void End()
    {
        if (!active) return;
        active = false;
        foreach (var t in marks) if (t != null) Destroy(t.gameObject);
        marks.Clear();
        HUD.Toast("The scent is gone - the controls are back to normal.", HUD.Info);
    }

    private void Update()
    {
        if (active)
        {
            float left = endsAt - Time.time;
            if (FocusTime.Active) endsAt += Time.deltaTime; // frozen like everything else
            // "???" wobbling over the heads, lavender petals drifting off the players
            for (int i = 0; i < marks.Count; i++)
                if (marks[i] != null) marks[i].transform.localPosition = new Vector3(Mathf.Sin(Time.time * 4f + i) * 0.08f, 1.25f + Mathf.Sin(Time.time * 3f + i) * 0.05f, 0f);
            petalIn -= Time.deltaTime;
            if (petalIn <= 0f)
            {
                petalIn = 0.18f;
                foreach (var p in PlayerController.All)
                    if (p != null) Fx.Burst(p.transform.position + (Vector3)Random.insideUnitCircle * 0.6f + Vector3.up * 0.4f, new Color(0.75f, 0.55f, 1f, 0.9f), 1, 0.7f);
            }
            if (left <= 0f || GameManager.Instance == null || !GameManager.Instance.IsRunning) End();
        }
        haze = Mathf.MoveTowards(haze, active ? 1f : 0f, Time.deltaTime * (active ? 3f : 1.5f));
        volume.weight = haze;
        colour.hueShift.value = Mathf.Sin(Time.time * 1.4f) * 25f * haze;
        // the room gently sways
        var cam = Camera.main;
        if (cam != null) cam.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.7f) * 2.2f * haze);
    }
}
