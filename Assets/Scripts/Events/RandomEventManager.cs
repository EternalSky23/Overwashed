using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;
using UnityEngine;

/// <summary>
/// 隨機事件 (scheduled, not blind):
///  - Kid           : runs in from the street and smears a cloth that is not inside a machine.
///  - Upgrade kit   : appears on the floor; use it on a machine for 2x speed.
///  - VIP customer  : pays double, but has less patience.
///
/// Every event has a minimum gap (BalanceConfig), events never come closer than 12 s to each other,
/// and they are postponed while the player load (OrderManager.Load) is above eventMaxLoad, so a rush
/// hour is not made impossible by a pile of events on top.
/// </summary>
public class RandomEventManager : MonoBehaviour
{
    public static RandomEventManager Instance { get; private set; }

    public enum EventKind { Kid, Kit, Vip, Nano, Basket, Foam, Blackout }

    private static readonly EventKind[] EventOrder =
        { EventKind.Kid, EventKind.Kit, EventKind.Vip, EventKind.Nano, EventKind.Basket, EventKind.Foam, EventKind.Blackout };

    public EventKind? ActiveEffect { get; private set; }
    public float EffectRemaining { get; private set; }
    public float EffectDuration { get; private set; }
    internal FoamZone Foam { get; private set; }

    public static bool NanoActive => Instance != null && Instance.ActiveEffect == EventKind.Nano;
    public static bool BasketActive => Instance != null && Instance.ActiveEffect == EventKind.Basket;

    public float FloorSpeed(Vector2 feet) => Foam != null && Foam.Contains(feet) ? B.foamSpeed : 1f;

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
        timers[EventKind.Nano] = 26f;
        timers[EventKind.Basket] = 61f;
        timers[EventKind.Foam] = 105f;
        timers[EventKind.Blackout] = B.blackoutGap * Random.Range(0.85f, 1.15f);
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
            case EventKind.Nano: return B.nanoGap;
            case EventKind.Basket: return B.basketGap;
            case EventKind.Foam: return B.foamGap;
            case EventKind.Blackout: return B.blackoutGap;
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
            if (GameData.Day != null && !GameData.Day.Allows(k)) continue;
            bool hasTimedEffect = k == EventKind.Nano || k == EventKind.Basket ||
                k == EventKind.Foam || k == EventKind.Blackout;
            if (hasTimedEffect && ActiveEffect.HasValue) continue;
            // Helpful events may still offer relief during a rush.
            if (k != EventKind.Kit && k != EventKind.Nano && k != EventKind.Basket && load > B.eventMaxLoad) continue;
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
            case EventKind.Nano: return StartEffect(k, B.nanoDuration);
            case EventKind.Basket: return StartEffect(k, B.basketDuration);
            case EventKind.Foam: return StartFoam();
            case EventKind.Blackout: return StartEffect(k, B.blackoutDuration);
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

    private bool StartFoam()
    {
        if (ActiveEffect.HasValue) return false;
        var washers = new List<MachineStation>();
        foreach (var s in stations)
        {
            if (s is MachineStation washer && washer.Kind == MachineKind.Washer && washer.IsRunning &&
                !washer.IsBlocked && washer.ProcessingSecondsLeft >= B.foamWarning &&
                washer.ClothInside != null && !washer.ClothInside.IsBroken)
                washers.Add(washer);
        }
        if (washers.Count == 0 || !StartEffect(EventKind.Foam, B.foamWarning + B.foamDuration)) return false;

        var source = washers[Random.Range(0, washers.Count)];
        Foam = new GameObject("Foam Spill").AddComponent<FoamZone>();
        Foam.transform.SetParent(transform, false);
        Foam.Init(source.Collider.bounds, B.foamWarning, B.foamDuration);
        return true;
    }

    internal void AdvanceEffect(float dt)
    {
        if (!ActiveEffect.HasValue) return;
        EffectRemaining = Mathf.Max(0f, EffectRemaining - dt);
        if (EffectRemaining <= 0f)
        {
            ClearEffect();
            return;
        }
        if (Foam != null) Foam.ShowAt(EffectDuration - EffectRemaining);
    }

    private void ClearEffect()
    {
        if (Foam != null)
        {
            Foam.gameObject.SetActive(false);
            Destroy(Foam.gameObject);
        }
        Foam = null;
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
