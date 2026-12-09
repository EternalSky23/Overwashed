using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 隨機事件 (scheduled, not blind):
///  - Kid           : runs in from the street and smears a cloth that is not inside a machine.
///  - Upgrade kit   : appears on the floor; use it on a machine for 2x speed.
///  - Machine jam   : a washer / dryer stops; hold E at it to fix it.
///  - Soap spill    : a slippery puddle slows you down; hold E to mop it.
///  - VIP customer  : pays double, but has less patience.
///
/// Every event has a minimum gap (BalanceConfig), events never come closer than 12 s to each other,
/// and they are postponed while the player load (OrderManager.Load) is above eventMaxLoad, so a rush
/// hour is not made impossible by a pile of events on top.
/// </summary>
public class RandomEventManager : MonoBehaviour
{
    public static RandomEventManager Instance { get; private set; }

    public enum EventKind { Kid, Kit, Jam, Spill, Vip }

    private Vector2 entrance;
    private Vector2[] floorPoints;
    private List<Station> stations;
    private readonly Dictionary<EventKind, float> timers = new Dictionary<EventKind, float>();
    private float sinceLastEvent;
    private readonly List<UpgradeKit> floorKits = new List<UpgradeKit>();

    /// <summary>Turn off automatic events (used by the scripted playtest).</summary>
    public bool AutoEvents { get; set; } = true;

    private static BalanceConfig B => GameData.Balance;

    public void Init(Vector2 entrancePos, Vector2[] backRoomFloorPoints, List<Station> allStations)
    {
        Instance = this;
        entrance = entrancePos;
        floorPoints = backRoomFloorPoints;
        stations = allStations;
        // first occurrence: somewhere after one gap (with a bit of randomness)
        timers[EventKind.Kid] = B.kidGap * Random.Range(0.8f, 1.2f);
        timers[EventKind.Kit] = B.kitGap * Random.Range(0.8f, 1.2f);
        timers[EventKind.Jam] = B.jamGap * Random.Range(1.0f, 1.3f);
        timers[EventKind.Spill] = B.spillGap * Random.Range(1.0f, 1.3f);
        timers[EventKind.Vip] = B.vipGap * Random.Range(1.2f, 1.5f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private float Gap(EventKind k)
    {
        switch (k)
        {
            case EventKind.Kid: return B.kidGap;
            case EventKind.Kit: return B.kitGap;
            case EventKind.Jam: return B.jamGap;
            case EventKind.Spill: return B.spillGap;
            default: return B.vipGap;
        }
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning || !AutoEvents) return;
        float dt = Time.deltaTime;
        sinceLastEvent += dt;

        var keys = new List<EventKind>(timers.Keys);
        foreach (var k in keys) timers[k] -= dt;

        if (sinceLastEvent < 12f) return;
        float load = OrderManager.Instance != null ? OrderManager.Instance.Load : 0f;

        foreach (var k in keys)
        {
            if (timers[k] > 0f) continue;
            // good events (kit) are allowed during a rush, bad ones wait
            if (k != EventKind.Kit && load > B.eventMaxLoad) continue;
            bool fired = Fire(k);
            timers[k] = Gap(k) * Random.Range(1f, 1.4f);
            if (fired)
            {
                sinceLastEvent = 0f;
                Debug.Log($"[EVENT] {k} at {GameManager.Instance.Elapsed:0}s (load {load:0.00})");
                break;
            }
        }
    }

    public bool Fire(EventKind k)
    {
        switch (k)
        {
            case EventKind.Kid: return SpawnKid() != null;
            case EventKind.Kit: return SpawnKit() != null;
            case EventKind.Jam: return JamMachine() != null;
            case EventKind.Spill: return SpawnSpill() != null;
            case EventKind.Vip: return SpawnVip() != null;
        }
        return false;
    }

    public Kid SpawnKid()
    {
        var go = new GameObject("Kid");
        go.transform.position = RoomManager.Street; // runs in through the entrance
        var kid = go.AddComponent<Kid>();
        kid.Init(entrance, stations);
        AudioManager.Play(AudioManager.Sfx.Kid, 0.9f, 2f);
        return kid;
    }

    public UpgradeKit SpawnKit()
    {
        floorKits.RemoveAll(k => k == null);
        if (floorKits.Count > 0) return null; // one kit on the floor at a time

        bool anyUpgradable = false;
        foreach (var s in stations)
        {
            if (s is MachineStation m && !m.IsUpgraded) anyUpgradable = true;
        }
        if (!anyUpgradable) return null;

        var go = new GameObject("UpgradeKit");
        go.transform.position = floorPoints[Random.Range(0, floorPoints.Length)];
        var kit = go.AddComponent<UpgradeKit>();
        floorKits.Add(kit);
        HUD.Toast("An upgrade kit appeared in the workshop! Bring it to a machine for 2x speed.", HUD.Good);
        FloatingText.Spawn(go.transform.position + Vector3.up * 0.6f, "UPGRADE KIT!", HUD.Good);
        return kit;
    }

    public MachineStation JamMachine()
    {
        var candidates = new List<MachineStation>();
        foreach (var s in stations)
        {
            if (s is MachineStation m && !m.IsJammed && (m.Kind == MachineKind.Washer || m.Kind == MachineKind.Dryer)) candidates.Add(m);
        }
        if (candidates.Count == 0) return null;
        // prefer a machine that is in use (that is what makes it an event)
        var busy = candidates.FindAll(m => m.IsRunning);
        var pick = busy.Count > 0 ? busy[Random.Range(0, busy.Count)] : candidates[Random.Range(0, candidates.Count)];
        if (!pick.Jam()) return null;
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.5f, 1.5f);
        HUD.Toast($"The {pick.Title} jammed! Hold E at it to fix it.", HUD.Warn);
        return pick;
    }

    public PuddleStation SpawnSpill()
    {
        if (PuddleStation.Count >= 2) return null;
        var p = floorPoints[Random.Range(0, floorPoints.Length)] + new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(-0.3f, 0.3f));
        var puddle = PuddleStation.Create(p);
        stations.Add(puddle);
        HUD.Toast("Someone spilled soap in the workshop! It's slippery - hold E to mop.", HUD.Warn);
        return puddle;
    }

    public Order SpawnVip()
    {
        var om = OrderManager.Instance;
        if (om == null || om.ActiveOrders.Count >= B.maxActiveOrders) return null;
        var o = om.SpawnOrder(null, null, null, true);
        HUD.Toast("A VIP customer! Double pay - but they are impatient.", HUD.Info);
        return o;
    }

    public UpgradeKit FindFloorKit(Vector2 pos, float radius)
    {
        floorKits.RemoveAll(k => k == null);
        foreach (var k in floorKits)
        {
            if (k.OnFloor && Vector2.Distance(pos, k.transform.position) <= radius) return k;
        }
        return null;
    }

    public void PickUpKit(UpgradeKit kit)
    {
        floorKits.Remove(kit);
    }
}
