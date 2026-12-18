using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;
using UnityEngine;

/// <summary>
/// 隨機事件 (scheduled, not blind):
///  - Kid           : runs in from the street and smears a cloth that is not inside a machine.
///  - Upgrade kit   : appears on the floor; use it on a machine for 2x speed.
///  - VIP customer  : pays double, but has less patience.
///  - Power cut     : the breaker trips: the workshop machines stop and the room goes black (a small light around
///                    each player) until someone switches it back on at the breaker box.
///  - Focus time    : time stands still for a few seconds, only the players move (slowly).
///  - Foam          : a running washer bubbles (warning), then foams over: the floor is slippery for a while.
///  - Overclock     : a machine runs 4x faster, but shoots each finished cloth out of its door.
///  - Lavender haze : the controls are reversed for a few seconds, the world turns purple and sways.
///  - Static cling  : the players are magnets: loose clothes stick to them in a chain, Space feeds the first in.
///  - Blind steam   : every cloth looks like a "?" box for a few seconds, the order cards are fogged too.
///  - Nano detergent: (good, timed) wrong steps cost no star for a while.
///  - Double basket : (good, timed) each player can carry up to 3 clothes for a while.
///
/// Every event has a minimum gap (BalanceConfig), events never come closer than 12 s to each other,
/// and they are postponed while the player load (OrderManager.Load) is above eventMaxLoad, so a rush
/// hour is not made impossible by a pile of events on top.
/// </summary>
public class RandomEventManager : MonoBehaviour
{
    public static RandomEventManager Instance { get; private set; }

    public enum EventKind { Kid, Kit, Vip, Power, Focus, Foam, Overclock, Lavender, Steam, Static, Nano, Basket }

    private static readonly EventKind[] EventOrder =
    {
        EventKind.Kid, EventKind.Kit, EventKind.Vip, EventKind.Power, EventKind.Focus, EventKind.Foam,
        EventKind.Overclock, EventKind.Lavender, EventKind.Steam, EventKind.Static, EventKind.Nano, EventKind.Basket,
    };

    // timed helper effects (nano detergent, double-deck basket): one at a time, shown by LaundryEventHUD
    public EventKind? ActiveEffect { get; private set; }
    public float EffectRemaining { get; private set; }
    public float EffectDuration { get; private set; }

    public static bool NanoActive => Instance != null && Instance.ActiveEffect == EventKind.Nano;
    public static bool BasketActive => Instance != null && Instance.ActiveEffect == EventKind.Basket;

    /// <summary>The overclocked machine right now (null when none) - the event card shows it.</summary>
    public MachineStation OverclockedMachine
    {
        get
        {
            if (stations == null) return null;
            foreach (var s in stations) if (s is MachineStation m && m.OverclockActive) return m;
            return null;
        }
    }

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
        timers[EventKind.Vip] = B.vipGap * Random.Range(1.2f, 1.5f);
        timers[EventKind.Power] = B.powerGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Focus] = B.focusGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Foam] = B.foamGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Overclock] = B.overclockGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Lavender] = B.lavenderGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Steam] = B.steamGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Static] = B.staticGap * Random.Range(0.6f, 0.9f);
        timers[EventKind.Nano] = B.nanoGap * Random.Range(0.35f, 0.5f);
        timers[EventKind.Basket] = B.basketGap * Random.Range(0.7f, 0.85f);
    }

    private void OnDestroy()
    {
        ClearEffect();
        if (Instance == this) Instance = null;
    }

    private float Gap(EventKind k)
    {
        switch (k)
        {
            case EventKind.Kid: return B.kidGap;
            case EventKind.Kit: return B.kitGap;
            case EventKind.Vip: return B.vipGap;
            case EventKind.Power: return B.powerGap;
            case EventKind.Focus: return B.focusGap;
            case EventKind.Foam: return B.foamGap;
            case EventKind.Overclock: return B.overclockGap;
            case EventKind.Lavender: return B.lavenderGap;
            case EventKind.Steam: return B.steamGap;
            case EventKind.Static: return B.staticGap;
            case EventKind.Nano: return B.nanoGap;
            case EventKind.Basket: return B.basketGap;
            default: throw new ArgumentOutOfRangeException(nameof(k));
        }
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning)
        {
            if (ActiveEffect.HasValue) ClearEffect();
            return;
        }
        if (FocusTime.Active) return; // the event clock (and the timed effects) stand still too

        float dt = Time.deltaTime;
        AdvanceEffect(dt);
        if (!AutoEvents || dt <= 0f) return;
        sinceLastEvent += dt;

        foreach (var k in EventOrder) timers[k] -= dt;

        if (sinceLastEvent < 12f) return;
        float load = OrderManager.Instance != null ? OrderManager.Instance.Load : 0f;

        foreach (var k in EventOrder)
        {
            if (timers[k] > 0f) continue;
            if (GameData.Day != null && !GameData.Day.Allows(k)) continue; // not today
            bool hasTimedEffect = k == EventKind.Nano || k == EventKind.Basket;
            if (hasTimedEffect && ActiveEffect.HasValue) continue;
            // good events (kit, focus time, nano, basket ...) are allowed during a rush, bad ones wait
            if (k != EventKind.Kit && k != EventKind.Focus && k != EventKind.Overclock && k != EventKind.Static &&
                k != EventKind.Nano && k != EventKind.Basket && load > B.eventMaxLoad) continue;
            bool fired = Fire(k);
            timers[k] = !fired && k == EventKind.Foam ? 3f : Gap(k) * Random.Range(1f, 1.4f);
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
            case EventKind.Vip: return SpawnVip() != null;
            case EventKind.Power: return CutPower();
            case EventKind.Focus: return StartFocus();
            case EventKind.Foam: return SpawnFoam() != null;
            case EventKind.Overclock: return StartOverclock() != null;
            case EventKind.Lavender: return StartLavender();
            case EventKind.Steam: return StartSteam();
            case EventKind.Static: return StartStatic();
            case EventKind.Nano: return StartEffect(k, B.nanoDuration);
            case EventKind.Basket: return StartEffect(k, B.basketDuration);
        }
        return false;
    }

    private bool StartEffect(EventKind kind, float duration)
    {
        if (ActiveEffect.HasValue || GameManager.Instance == null || !GameManager.Instance.IsRunning) return false;
        ActiveEffect = kind;
        EffectRemaining = EffectDuration = duration;
        return true;
    }

    internal void AdvanceEffect(float dt)
    {
        if (!ActiveEffect.HasValue) return;
        EffectRemaining = Mathf.Max(0f, EffectRemaining - dt);
        if (EffectRemaining <= 0f) ClearEffect();
    }

    private void ClearEffect()
    {
        ActiveEffect = null;
        EffectRemaining = 0f;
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

    /// <summary>The breaker trips - only when it matters (a machine in the workshop is running) and there is a
    /// breaker box to switch it back on.</summary>
    public bool CutPower(bool force = false)
    {
        if (PowerCut.Instance == null || PowerCut.Out || FindObjectOfType<BreakerBoxStation>() == null) return false;
        bool running = false;
        foreach (var s in stations) if (s is MachineStation m && m.Room == Room.Back && m.IsRunning) running = true;
        if (!running && !force) return false;
        return PowerCut.Instance.Trip();
    }

    /// <summary>A workshop machine (washer, dryer, dry cleaner) is overclocked - preferably one that is running.</summary>
    public MachineStation StartOverclock(bool force = false, MachineStation which = null)
    {
        var running = new List<MachineStation>();
        var any = new List<MachineStation>();
        foreach (var s in stations)
        {
            if (!(s is MachineStation m) || m.Room != Room.Back || m.IsBlocked || m.OverclockActive) continue;
            any.Add(m);
            if (m.IsRunning) running.Add(m);
        }
        foreach (var s in stations) if (s is MachineStation m && m.OverclockActive) return null; // one at a time
        MachineStation pick = which;
        if (pick == null)
        {
            if (running.Count > 0) pick = running[Random.Range(0, running.Count)];
            else if (force && any.Count > 0) pick = any[Random.Range(0, any.Count)];
        }
        if (pick == null) return null;
        pick.StartOverclock();
        HUD.Toast($"The {pick.Title} is about to overclock: 4x speed, and it shoots the clothes out - catch them at its door!", HUD.Warn);
        return pick;
    }

    /// <summary>A running washer in the workshop foams over (one foam patch at a time).</summary>
    public FoamBurst SpawnFoam(bool force = false)
    {
        if (FoamBurst.AnyActive) return null;
        var pick = new List<MachineStation>();
        foreach (var s in stations)
            if (s is MachineStation m && m.Kind == MachineKind.Washer && m.Room == Room.Back && !m.IsBlocked && (m.IsRunning || force)) pick.Add(m);
        if (pick.Count == 0) return null;
        return FoamBurst.Create(pick[Random.Range(0, pick.Count)]);
    }

    /// <summary>Time stands still - only when there is something to set straight (an order open).</summary>
    public bool StartFocus(bool force = false)
    {
        if (FocusTime.Instance == null || FocusTime.Active) return false;
        if (!force && (OrderManager.Instance == null || OrderManager.Instance.ActiveOrders.Count == 0)) return false;
        return FocusTime.Instance.Begin();
    }

    /// <summary>Reversed controls for a few seconds (not on top of focus time).</summary>
    public bool StartLavender(bool force = false)
    {
        if (LavenderHaze.Instance == null || LavenderHaze.Active || FocusTime.Active) return false;
        return LavenderHaze.Instance.Begin();
    }

    /// <summary>Blind steam - only with clothes in the shop to mix up.</summary>
    public bool StartSteam(bool force = false)
    {
        if (BlindSteam.Instance == null || BlindSteam.Active) return false;
        if (!force && (OrderManager.Instance == null || OrderManager.Instance.ActiveOrders.Count < 2)) return false;
        return BlindSteam.Instance.Begin();
    }

    /// <summary>Static cling - only with a few orders around (something to stick).</summary>
    public bool StartStatic(bool force = false)
    {
        if (StaticCling.Instance == null || StaticCling.Active) return false;
        if (!force && (OrderManager.Instance == null || OrderManager.Instance.ActiveOrders.Count < 2)) return false;
        return StaticCling.Instance.Begin();
    }

    public Order SpawnVip()
    {
        var om = OrderManager.Instance;
        if (om == null || om.ActiveOrders.Count >= Mathf.RoundToInt(B.maxActiveOrders * GameData.CustomerScale)) return null;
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
