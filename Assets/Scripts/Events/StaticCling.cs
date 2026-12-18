using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Random event "Static Katamari": a wool sweater charged the whole shop and the players turn into magnets. Walking
/// past loose clothes (on a table, the drop-off counter or the floor) makes them stick, one behind the other, like a
/// snake's tail (at most staticMax). Space at a station with free hands feeds the first one straight in. When it
/// wears off, whatever still clings drops to the floor around the player.
/// </summary>
public class StaticCling : MonoBehaviour
{
    public static StaticCling Instance { get; private set; }
    public static bool Active => Instance != null && Instance.active;

    private class Chain
    {
        public readonly List<ClothBase> items = new List<ClothBase>();
        public readonly List<Vector2> trail = new List<Vector2>(); // the player's feet, newest first
    }

    private bool active;
    private float endsAt, sparkIn;
    private readonly Dictionary<PlayerController, Chain> chains = new Dictionary<PlayerController, Chain>();
    private readonly Dictionary<ClothBase, float> noStickUntil = new Dictionary<ClothBase, float>();
    private const float Gap = 0.55f;      // distance between the links of the chain
    private const float StickReach = 1.15f; // from the player's middle: just walking along a table is enough

    public static StaticCling Create()
    {
        var go = new GameObject("StaticCling");
        Instance = go.AddComponent<StaticCling>();
        return Instance;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public float SecondsLeft => active ? Mathf.Max(0f, endsAt - Time.time) : 0f;

    /// <summary>The clothes stuck to this player, first one first.</summary>
    public static IReadOnlyList<ClothBase> ChainOf(PlayerController p)
    {
        if (Instance == null || p == null || !Instance.chains.TryGetValue(p, out var c)) return System.Array.Empty<ClothBase>();
        c.items.RemoveAll(x => x == null);
        return c.items;
    }

    /// <summary>Who this cloth is stuck to, or null.</summary>
    public static PlayerController StuckTo(ClothBase cloth)
    {
        if (Instance == null || cloth == null) return null;
        foreach (var kv in Instance.chains) if (kv.Value.items.Contains(cloth)) return kv.Key;
        return null;
    }

    public bool Begin()
    {
        if (active) return false;
        active = true;
        endsAt = Time.time + GameData.Balance.staticTime;
        chains.Clear();
        AudioManager.Play(AudioManager.Sfx.Upgrade, 0.9f, 1.8f);
        HUD.Banner("STATIC CLING!", new Color(0.55f, 0.8f, 1f));
        HUD.Toast("Static! Walk past clothes to stick them to you. Space at a station puts the first one in.", HUD.Good);
        foreach (var p in PlayerController.All)
            if (p != null) Fx.Burst(p.transform.position + Vector3.up * 0.5f, new Color(0.55f, 0.8f, 1f), 16, 2.6f);
        return true;
    }

    public void End()
    {
        if (!active) return;
        active = false;
        // whatever still clings falls off around its player
        foreach (var kv in chains)
        {
            foreach (var c in kv.Value.items)
            {
                if (c == null) continue;
                Vector2 from = c.transform.position;
                FloorCloth.Launch(c, from, FloorCloth.LandingSpot(from, 0.4f, 1.4f));
            }
        }
        chains.Clear();
        HUD.Toast("The static is gone - anything still stuck to you dropped to the floor.", HUD.Info);
    }

    /// <summary>Space with free hands at a station: the first cloth of the chain jumps into the hands (the station
    /// then takes it as usual). True when there was one.</summary>
    public static bool FeedFirst(PlayerController p)
    {
        if (!Active || p == null || !p.CanTakeCloth || !Instance.chains.TryGetValue(p, out var chain)) return false;
        chain.items.RemoveAll(x => x == null);
        if (chain.items.Count == 0) return false;
        var c = chain.items[0];
        chain.items.RemoveAt(0);
        Instance.noStickUntil[c] = Time.time + 1.5f; // don't snap it right back off the station
        c.transform.rotation = Quaternion.identity;
        p.TakeCloth(c);
        return true;
    }

    private void Update()
    {
        if (!active) return;
        if (Time.time >= endsAt || GameManager.Instance == null || !GameManager.Instance.IsRunning) { End(); return; }
        if (FocusTime.Active) endsAt += Time.deltaTime;
        int max = GameData.Balance.staticMax;
        foreach (var p in PlayerController.All)
        {
            if (p == null) continue;
            if (!chains.TryGetValue(p, out var chain)) chains[p] = chain = new Chain();
            Vector2 feet = (Vector2)p.transform.position + new Vector2(0f, -0.15f);
            // the trail: a point every few centimetres the player walks
            if (chain.trail.Count == 0 || Vector2.Distance(chain.trail[0], feet) > 0.08f) chain.trail.Insert(0, feet);
            if (chain.trail.Count > 200) chain.trail.RemoveRange(200, chain.trail.Count - 200);
            chain.items.RemoveAll(x => x == null || x.transform.parent != null); // picked up / placed somewhere
            if (chain.items.Count < max) TryStick(p, chain, p.transform.position);
            // each link sits further back along the trail, bobbing a little
            for (int i = 0; i < chain.items.Count; i++)
            {
                var c = chain.items[i];
                var at = PointBack(chain.trail, Gap * (i + 1));
                var pos = Vector2.Lerp(c.transform.position, at + Vector2.up * 0.25f, Time.deltaTime * 14f);
                c.transform.position = pos;
                c.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 6f + i) * 10f);
                c.SetSorting(i % 2 == 0 ? 8 : 9);
            }
        }
        // blue crackles around the magnets
        sparkIn -= Time.deltaTime;
        if (sparkIn <= 0f)
        {
            sparkIn = 0.12f;
            foreach (var kv in chains)
            {
                if (kv.Key == null) continue;
                Fx.Burst(kv.Key.transform.position + (Vector3)Random.insideUnitCircle * 0.45f + Vector3.up * 0.4f, new Color(0.55f, 0.85f, 1f), 1, 1.6f);
                if (kv.Value.items.Count > 0)
                {
                    var c = kv.Value.items[Random.Range(0, kv.Value.items.Count)];
                    if (c != null) Fx.Burst(c.transform.position, new Color(0.65f, 0.9f, 1f), 1, 1.2f);
                }
            }
        }
    }

    private static Vector2 PointBack(List<Vector2> trail, float dist)
    {
        float walked = 0f;
        for (int i = 1; i < trail.Count; i++)
        {
            float d = Vector2.Distance(trail[i - 1], trail[i]);
            if (walked + d >= dist) return Vector2.Lerp(trail[i - 1], trail[i], (dist - walked) / d);
            walked += d;
        }
        return trail.Count > 0 ? trail[trail.Count - 1] + Vector2.down * (dist - walked) : Vector2.zero;
    }

    private void TryStick(PlayerController p, Chain chain, Vector2 feet)
    {
        ClothBase got = null;
        // loose clothes on tables and the drop-off counter
        foreach (var st in FindObjectsOfType<Station>())
        {
            bool loose = st is TableStation || (st is CounterStation cs && !cs.ForPickup);
            if (!loose || st.IsBlocked) continue;
            foreach (var c in st.ClothesHere())
            {
                if (c == null || Vector2.Distance(c.transform.position, feet) > StickReach) continue;
                if (noStickUntil.TryGetValue(c, out var until) && Time.time < until) continue;
                if (st.NpcTake(c) != null) { got = c; break; }
            }
            if (got != null) break;
        }
        // and clothes lying on the floor
        if (got == null)
        {
            var f = FloorCloth.FindNear(feet, StickReach);
            if (f != null && !(noStickUntil.TryGetValue(f, out var u) && Time.time < u))
            {
                FloorCloth.PickedUp(f);
                got = f;
            }
        }
        if (got == null) return;
        got.transform.SetParent(null, true);
        got.CurrentStation = null;
        got.SetHidden(false);
        got.SetResting(false);
        got.SetBadgeTransform(Quaternion.identity, Vector3.one);
        got.transform.localScale = Vector3.one * ClothBase.Size;
        chain.items.Add(got);
        AudioManager.Play(AudioManager.Sfx.Pickup, 0.7f, 1.6f, 0.1f);
        Fx.Burst(got.transform.position, new Color(0.55f, 0.85f, 1f), 6, 1.8f);
        FloatingText.Spawn(got.transform.position + Vector3.up * 0.5f, "ZAP!", new Color(0.55f, 0.85f, 1f), 0.7f);
    }

    /// <summary>Tests: stick this cloth to the player now.</summary>
    public void DebugStick(PlayerController p, ClothBase c)
    {
        if (!chains.TryGetValue(p, out var chain)) chains[p] = chain = new Chain();
        c.transform.SetParent(null, true);
        c.CurrentStation = null;
        chain.items.Add(c);
    }
}
