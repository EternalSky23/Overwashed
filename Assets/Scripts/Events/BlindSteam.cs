using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Random event "Blind Box Steam": a steam pipe bursts and thick steam rolls through the shop. For a few seconds
/// every cloth is wrapped in a puff of steam (no type, stars, stain or order tag) and the order cards lose their
/// pictures and where-is lines - the players have to remember which box is which.
/// </summary>
public class BlindSteam : MonoBehaviour
{
    public static BlindSteam Instance { get; private set; }
    public static bool Active => Instance != null && Instance.active;
    /// <summary>The steam puff a cloth is wrapped in (two frames, so it swirls).</summary>
    public static string PuffKey => Mathf.Repeat(Time.time, 0.6f) < 0.3f ? "steam_puff" : "steam_puff_b";

    private bool active;
    private float endsAt, fog, refreshIn;
    private readonly List<(SpriteRenderer r, Vector2 home, float speed, float phase, float size)> clouds =
        new List<(SpriteRenderer, Vector2, float, float, float)>();

    public static BlindSteam Create()
    {
        var go = new GameObject("BlindSteam");
        var b = go.AddComponent<BlindSteam>();
        Instance = b;
        // big soft clouds drifting over both rooms, above the stations (order 26) but under the HUD
        foreach (var room in new[] { RoomManager.BackBounds, RoomManager.FrontBounds })
        {
            for (int i = 0; i < 14; i++)
            {
                var r = new GameObject("SteamCloud").AddComponent<SpriteRenderer>();
                r.transform.SetParent(go.transform, false);
                r.sprite = PixelArt.Get("steam_cloud");
                r.sortingOrder = 26;
                r.color = new Color(1f, 1f, 1f, 0f);
                var home = new Vector2(Random.Range(room.xMin, room.xMax), Random.Range(room.yMin + 0.5f, room.yMax - 0.5f));
                b.clouds.Add((r, home, Random.Range(0.3f, 0.7f) * (Random.value < 0.5f ? -1f : 1f), Random.value * 10f, Random.Range(3f, 5f)));
            }
        }
        return b;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public float SecondsLeft => active ? Mathf.Max(0f, endsAt - Time.time) : 0f;

    public bool Begin()
    {
        if (active) return false;
        active = true;
        endsAt = Time.time + GameData.Balance.steamTime;
        AudioManager.Play(AudioManager.Sfx.Spray, 1f, 0.5f);
        HUD.Banner("BLIND STEAM!", new Color(0.9f, 0.95f, 1f));
        HUD.Toast("A steam pipe burst! Every cloth is lost in a puff of steam - remember which is which!", HUD.Warn);
        RefreshClothes();
        return true;
    }

    public void End()
    {
        if (!active) return;
        active = false;
        RefreshClothes();
        HUD.Toast("The steam clears - you can see the clothes again.", HUD.Info);
    }

    private static void RefreshClothes()
    {
        foreach (var c in FindObjectsOfType<ClothBase>()) c.RefreshLook();
    }

    private void Update()
    {
        if (active)
        {
            if (FocusTime.Active) endsAt += Time.deltaTime; // frozen like everything else
            // clothes made during the steam (new orders) turn into boxes too
            refreshIn -= Time.deltaTime;
            if (refreshIn <= 0f) { refreshIn = 0.15f; RefreshClothes(); }
            if (Time.time >= endsAt || GameManager.Instance == null || !GameManager.Instance.IsRunning) End();
        }
        fog = Mathf.MoveTowards(fog, active ? 1f : 0f, Time.deltaTime * (active ? 1.5f : 0.8f));
        foreach (var c in clouds)
        {
            c.r.enabled = fog > 0.01f;
            if (!c.r.enabled) continue;
            float t = Time.time;
            c.r.transform.position = c.home + new Vector2(Mathf.Sin(t * 0.15f * c.speed + c.phase) * 3f, Mathf.Sin(t * 0.4f + c.phase) * 0.4f);
            c.r.transform.localScale = Vector3.one * c.size * (1f + 0.08f * Mathf.Sin(t * 0.8f + c.phase));
            c.r.color = new Color(1f, 1f, 1f, 0.55f * fog);
        }
    }
}
