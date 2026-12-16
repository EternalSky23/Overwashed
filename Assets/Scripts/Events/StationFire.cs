using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A fire on a station (an overheated dryer / dry cleaner, or one it spread to). While it burns the station can't be
/// used, flames and smoke rise from it and every <see cref="BalanceConfig.fireSpreadEvery"/> seconds it spreads to
/// the nearest machine or table within range (at most <see cref="BalanceConfig.fireMaxSpots"/> fires at once).
/// Put it out with the extinguisher (hold E); then the station cools down for a few seconds (its bar fills up).
/// </summary>
public class StationFire : MonoBehaviour
{
    private static readonly List<StationFire> All = new List<StationFire>();
    private static GameBootstrap game;

    public bool Burning { get; private set; }
    public bool Cooling { get; private set; }
    /// <summary>Seconds of cooling left (0 when not cooling).</summary>
    public float CoolLeft => Cooling ? Mathf.Max(0f, coolLeft) : 0f;
    /// <summary>0..1 of the spraying needed to put it out.</summary>
    public float Progress { get; private set; }

    private static readonly Color CoolColor = new Color(1f, 0.75f, 0.3f); // warm orange, like the COOLING text

    private Station station;
    private SpriteRenderer[] flames;
    private Vector2[] flameAt;
    private WorldBar bar;
    private WorldText label;
    private float spreadIn, coolLeft, smokeIn, crackleIn, sprayFx, sprayedAt = -1f;

    public static int BurningCount
    {
        get { int n = 0; foreach (var f in All) if (f != null && f.Burning) n++; return n; }
    }

    /// <summary>The burning station nearest to pos (null when nothing burns).</summary>
    public static Station NearestBurning(Vector2 pos)
    {
        Station best = null;
        float bestD = float.MaxValue;
        foreach (var f in All)
        {
            if (f == null || !f.Burning) continue;
            float d = Vector2.Distance(pos, f.transform.position);
            if (d < bestD) { bestD = d; best = f.station; }
        }
        return best;
    }

    public static StationFire Attach(Station st)
    {
        var f = st.gameObject.AddComponent<StationFire>();
        f.station = st;
        var size = st.Collider != null ? st.Collider.size : Vector2.one;
        // three flames over the station, one bigger in the middle
        f.flameAt = new[] { new Vector2(-size.x * 0.28f, size.y * 0.05f), new Vector2(0f, size.y * 0.22f), new Vector2(size.x * 0.28f, size.y * 0.0f) };
        f.flames = new SpriteRenderer[3];
        for (int i = 0; i < 3; i++)
        {
            var sr = new GameObject("Flame" + i).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(st.transform, false);
            sr.transform.localPosition = f.flameAt[i];
            sr.transform.localScale = Vector3.one * (i == 1 ? 1.25f : 0.95f);
            sr.sortingOrder = 25 + (i == 1 ? 1 : 0);
            sr.enabled = false;
            f.flames[i] = sr;
        }
        f.bar = WorldBar.Create(st.transform, new Vector2(0f, size.y * 0.5f + 0.75f), 1.1f);
        f.bar.Show(false);
        f.label = WorldText.Create(st.transform, new Vector2(0f, size.y * 0.5f + 1.0f), "", 0.26f, HUD.Bad, 31);
        return f;
    }

    private void Awake() => All.Add(this);
    private void OnDestroy() => All.Remove(this);

    public void Ignite()
    {
        Burning = true;
        Cooling = false;
        Progress = 0f;
        spreadIn = GameData.Balance.fireSpreadEvery;
        foreach (var f in flames) f.enabled = true;
        station.SetScorch(0.75f);
        Fx.Smoke(transform.position + Vector3.up * 0.4f, 10);
        Fx.Burst(transform.position + Vector3.up * 0.3f, new Color(1f, 0.55f, 0.1f), 14, 2.4f);
        FloatingText.Spawn(transform.position + Vector3.up * 1.1f, "FIRE!", HUD.Bad);
        AudioManager.Play(AudioManager.Sfx.Fire, 0.9f);
    }

    /// <summary>Player with the extinguisher holds E at the fire.</summary>
    public void Spray(float dt, Vector2 from, int sprayOrder = 45)
    {
        if (!Burning) return;
        sprayedAt = Time.time;
        Progress += dt / Mathf.Max(0.1f, GameData.Balance.extinguishTime);
        bar.Show(true);
        bar.SetValue(Progress, new Color(0.85f, 0.95f, 1f));
        sprayFx -= dt;
        if (sprayFx <= 0f)
        {
            sprayFx = 0.035f;
            Vector2 to = (Vector2)transform.position + Vector2.up * 0.2f;
            Fx.Spray(from, to, sprayOrder);
        }
        crackleIn -= dt;
        if (crackleIn <= 0f) { crackleIn = 0.3f; AudioManager.Play(AudioManager.Sfx.Spray, 0.55f, 1f, 0.1f); }
        if (Progress >= 1f) PutOut();
    }

    private void PutOut()
    {
        Burning = false;
        Cooling = true;
        coolLeft = GameData.Balance.fireCoolTime;
        Progress = 0f;
        // the bar now fills up while it cools: usable again when it is full
        bar.Show(true);
        bar.SetValue(0f, CoolColor);
        foreach (var f in flames) f.enabled = false;
        Fx.Steam(transform.position + Vector3.up * 0.5f, 10);
        Fx.Smoke(transform.position + Vector3.up * 0.4f, 6);
        HUD.Toast($"Fire on the {station.Title} is out! It needs a moment to cool down.", HUD.Good);
        FloatingText.Spawn(transform.position + Vector3.up * 1.1f, "Fire out!", HUD.Good);
    }

    /// <summary>Tests: spread to a neighbour now.</summary>
    public bool DebugSpreadNow() => Spread();

    private bool Spread()
    {
        var b = GameData.Balance;
        if (BurningCount >= b.fireMaxSpots) return false;
        if (game == null) game = FindObjectOfType<GameBootstrap>();
        if (game == null) return false;
        Station best = null;
        float bestD = b.fireSpreadRange;
        foreach (var s in game.Stations)
        {
            if (s == null || s == station || !s.CanBurn || s.IsBlocked || s.Room != station.Room) continue;
            float d = Vector2.Distance(s.transform.position, station.transform.position);
            if (d <= bestD) { bestD = d; best = s; }
        }
        return best != null && best.Ignite($"The fire spread to the {best.Title}! Grab the extinguisher on the left wall!");
    }

    private void Update()
    {
        if (Burning)
        {
            // flicker: each flame swaps frames and sways a little, out of step with the others
            for (int i = 0; i < flames.Length; i++)
            {
                int frame = Mathf.FloorToInt(Time.time * 9f + i * 1.7f) % 3;
                flames[i].sprite = PixelArt.Get("fire_" + frame);
                float sway = Mathf.Sin(Time.time * 7f + i * 2.1f) * 0.04f;
                flames[i].transform.localPosition = flameAt[i] + new Vector2(sway, 0f);
            }
            label.SetText(Mathf.Repeat(Time.time, 0.6f) < 0.4f ? "FIRE!" : "");
            label.SetColor(HUD.Bad);
            smokeIn -= Time.deltaTime;
            if (smokeIn <= 0f) { smokeIn = 0.25f; Fx.Smoke(transform.position + Vector3.up * 0.9f, 1); }
            // spraying stopped: the fire slowly comes back
            if (Time.time - sprayedAt > 0.4f && Progress > 0f)
            {
                Progress = Mathf.Max(0f, Progress - Time.deltaTime * 0.25f);
                bar.SetValue(Progress, new Color(0.85f, 0.95f, 1f));
                if (Progress <= 0f) bar.Show(false);
            }
            if (!FocusTime.Active) spreadIn -= Time.deltaTime;
            if (spreadIn <= 0f)
            {
                spreadIn = GameData.Balance.fireSpreadEvery;
                Spread();
            }
            return;
        }
        if (Cooling)
        {
            if (!FocusTime.Active) coolLeft -= Time.deltaTime;
            float left = Mathf.Clamp01(coolLeft / Mathf.Max(0.1f, GameData.Balance.fireCoolTime));
            station.SetScorch(left * 0.6f);
            bar.SetValue(1f - left, CoolColor);
            label.SetText("COOLING");
            label.SetColor(HUD.Warn);
            smokeIn -= Time.deltaTime;
            if (smokeIn <= 0f) { smokeIn = 0.6f; Fx.Steam(transform.position + Vector3.up * 0.6f, 1); }
            if (coolLeft <= 0f)
            {
                Cooling = false;
                station.SetScorch(0f);
                label.SetText("");
                bar.Show(false);
                FloatingText.Spawn(transform.position + Vector3.up * 1.1f, "READY", HUD.Good, 1f);
            }
        }
    }
}
