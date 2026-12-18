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
/// The event director decides WHEN and WHICH (all numbers in BalanceConfig):
///  - when: a random roll at about one event per eventMeanGap seconds, times the day's intensity (eventIntensity:
///    busy from the start, busier towards closing time); never in the first eventWarmup seconds, never closer than
///    eventMinSpacing to the last event.
///  - which: a weighted draw. Weight = base weight (eventWeights, all 1 by default) x freshness (not happened yet today: eventUnseenBonus; each time it happens: x eventRepeatFactor, which
///    wears off after eventForgetTime seconds). An event also waits eventCooldownShare of its gap after it happened.
///  - bad events wait while the player load (OrderManager.Load) is above eventMaxLoad, so a rush hour is not made
///    impossible by a pile of events on top.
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
    private readonly Dictionary<EventKind, float> repeats = new Dictionary<EventKind, float>();
    private readonly Dictionary<EventKind, int> fired = new Dictionary<EventKind, int>();
    private float sinceLastEvent, retry;
    private bool eventDue;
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
        foreach (var k in EventOrder) { timers[k] = 0f; repeats[k] = 0f; fired[k] = 0; }
        sinceLastEvent = 0f; eventDue = false; retry = 0f;
    }

    private void OnDestroy()
    {
        ClearEffect(false);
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
            if (ActiveEffect.HasValue) ClearEffect(false);
            if (!closedDown && GameManager.Instance != null)
            {
                // closing time: the events that would carry on behind the result screen stop
                closedDown = true;
                if (PowerCut.Instance != null) PowerCut.Instance.EndQuietly();
                FoamBurst.ClearAll();
            }
            return;
        }
        closedDown = false;
        if (FocusTime.Active) return; // the event clock (and the timed effects) stand still too

        float dt = Time.deltaTime;
        AdvanceEffect(dt);
        if (dt <= 0f) return;
        sinceLastEvent += dt;
        foreach (var k in EventOrder)
        {
            timers[k] -= dt;                                                        // per-event cooldown
            repeats[k] = Mathf.Max(0f, repeats[k] - dt / B.eventForgetTime);         // repeats wear off
        }
        if (!AutoEvents) return;
        if (DayPlan.Current != null) { PlayPlan(dt); return; } // a planned day: the events come at their times
        if (GameManager.Instance.Elapsed < B.eventWarmup || sinceLastEvent < B.eventMinSpacing) return;

        // the event clock: a random roll at a rate that follows the day (quiet start, busy close) ...
        if (!eventDue && Random.value < dt * Intensity / B.eventMeanGap) eventDue = true;
        if (!eventDue) return;
        // ... then, once due, the director picks one (tried twice a second until one can happen)
        retry -= dt;
        if (retry > 0f) return;
        retry = 0.5f;
        if (PickAndFire()) eventDue = false;
    }

    // ---------------- The day plan ----------------

    private int planNext;
    private readonly List<EventKind> planDue = new List<EventKind>();
    private float planRetry;
    private float planLastFired = -999f;

    /// <summary>Planned events start at their time. One that can't start yet (no machine running for a power cut or
    /// an overclock, a kit still lying around ...) is tried again twice a second until it can: later, never skipped.
    /// VIPs are planned as customers (OrderManager), not here.</summary>
    private void PlayPlan(float dt)
    {
        var plan = DayPlan.Current;
        float now = GameManager.Instance.Elapsed;
        while (planNext < plan.Events.Count && plan.Events[planNext].At <= now)
        {
            if (plan.Events[planNext].Kind != EventKind.Vip) planDue.Add(plan.Events[planNext].Kind);
            planNext++;
        }
        if (planDue.Count == 0) return;
        planRetry -= dt;
        if (planRetry > 0f) return;
        planRetry = 0.5f;
        // one that had to wait must not come right on top of the last one
        if (now - planLastFired < B.eventMinSpacing) return;
        for (int i = 0; i < planDue.Count; i++)
        {
            var k = planDue[i];
            if (!Fire(k)) continue;
            Debug.Log($"[EVENT] {k} at {now:0}s (planned)");
            Record(k);
            planLastFired = now;
            planDue.RemoveAt(i);
            return; // one at a time
        }
    }

    // ---------------- The event director ----------------

    /// <summary>How far into the day we are: 0 = opening, 1 = closing time (Endless: ramps up over eventEndlessRamp).</summary>
    public float DayProgress
    {
        get
        {
            var gm = GameManager.Instance;
            if (gm == null) return 0f;
            float len = gm.Endless ? B.eventEndlessRamp : gm.RoundLength;
            return len > 0f ? Mathf.Clamp01(gm.Elapsed / len) : 0f;
        }
    }

    /// <summary>The event rate multiplier right now (eventIntensity: start / middle / closing time).</summary>
    public float Intensity => EventWeight.Curve3(B.eventIntensity.x, B.eventIntensity.y, B.eventIntensity.z, DayProgress);

    /// <summary>How many times an event happened today.</summary>
    public int TimesFired(EventKind k) => fired.TryGetValue(k, out int n) ? n : 0;

    /// <summary>The weight of an event right now (0 when it can't happen now) - its chance is its share of the sum.</summary>
    public float WeightNow(EventKind k)
    {
        float load = OrderManager.Instance != null ? OrderManager.Instance.Load : 0f;
        return CanPick(k, load) ? Weight(WeightOf(k), TimesFired(k), repeats[k], B) : 0f;
    }

    /// <summary>
    /// The director's formula: base weight x freshness. Freshness: never happened today =
    /// eventUnseenBonus; after that eventRepeatFactor ^ (recent repeats), where each repeat is forgotten after
    /// eventForgetTime seconds - so what came a lot lately gets rarer, and what hasn't come gets likelier.
    /// </summary>
    public static float Weight(EventWeight w, int timesFired, float recentRepeats, BalanceConfig b)
    {
        if (w == null) return 0f;
        float fresh = timesFired == 0 ? b.eventUnseenBonus : Mathf.Pow(b.eventRepeatFactor, recentRepeats);
        return Mathf.Max(0f, w.weight) * fresh;
    }

    public static EventWeight WeightOf(EventKind k)
    {
        if (B.eventWeights != null) foreach (var w in B.eventWeights) if (w != null && w.kind == k) return w;
        foreach (var w in EventWeight.Defaults()) if (w.kind == k) return w; // not in the asset: the default
        return null;
    }

    private bool CanPick(EventKind k, float load)
    {
        if (timers[k] > 0f) return false;                                         // its cooldown
        if (GameData.Day != null && !GameData.Day.Allows(k)) return false;        // not today
        if ((k == EventKind.Nano || k == EventKind.Basket) && ActiveEffect.HasValue) return false;
        // good events (kit, focus time, nano, basket ...) are allowed during a rush, bad ones wait
        bool good = k == EventKind.Kit || k == EventKind.Focus || k == EventKind.Overclock || k == EventKind.Static ||
                    k == EventKind.Nano || k == EventKind.Basket;
        return good || load <= B.eventMaxLoad;
    }

    private readonly List<EventKind> pickKinds = new List<EventKind>();
    private readonly List<float> pickWeights = new List<float>();

    /// <summary>A weighted draw among the events that can happen now; one that can't start after all (no running
    /// washer for the foam ...) is dropped and the draw goes again.</summary>
    private bool PickAndFire()
    {
        float load = OrderManager.Instance != null ? OrderManager.Instance.Load : 0f;
        float p = DayProgress;
        pickKinds.Clear(); pickWeights.Clear();
        float sum = 0f;
        foreach (var k in EventOrder)
        {
            if (!CanPick(k, load)) continue;
            float w = Weight(WeightOf(k), TimesFired(k), repeats[k], B);
            if (w <= 0f) continue;
            pickKinds.Add(k); pickWeights.Add(w); sum += w;
        }
        while (pickKinds.Count > 0)
        {
            float r = Random.value * sum;
            int i = 0;
            for (; i < pickKinds.Count - 1; i++) { r -= pickWeights[i]; if (r <= 0f) break; }
            var k = pickKinds[i];
            if (Fire(k))
            {
                Debug.Log($"[EVENT] {k} at {GameManager.Instance.Elapsed:0}s (day {p:P0}, load {load:0.00}, " +
                          $"chance {pickWeights[i] / sum:P0}, {TimesFired(k)} before today)");
                Record(k);
                return true;
            }
            timers[k] = 3f; // couldn't start (nothing to do it to): ask again a bit later
            sum -= pickWeights[i];
            pickKinds.RemoveAt(i); pickWeights.RemoveAt(i);
        }
        return false;
    }

    /// <summary>An event happened: start its cooldown and count it (it gets rarer for a while).</summary>
    private void Record(EventKind k)
    {
        fired[k] = TimesFired(k) + 1;
        repeats[k] += 1f;
        timers[k] = Gap(k) * B.eventCooldownShare;
        sinceLastEvent = 0f;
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

    /// <summary>
    /// Start an event right now, whatever the day and the shop look like (the number keys, for testing and demos):
    /// skips the "only when it matters" checks; a timed helper effect replaces the one going on. False when it
    /// really can't happen (e.g. the same event is already on, or there is no washer in this day's shop).
    /// </summary>
    public bool ForceFire(EventKind k)
    {
        if (!ForceStart(k)) return false;
        Record(k); // counts like any other event: the director makes it rarer for a while
        return true;
    }

    private bool ForceStart(EventKind k)
    {
        switch (k)
        {
            case EventKind.Kid: return SpawnKid() != null;
            case EventKind.Kit: return SpawnKit() != null;
            case EventKind.Vip: return SpawnVip() != null;
            case EventKind.Power: return CutPower(true);
            case EventKind.Focus: return StartFocus(true);
            case EventKind.Foam: return SpawnFoam(true) != null;
            case EventKind.Overclock: return StartOverclock(true) != null;
            case EventKind.Lavender: return StartLavender(true);
            case EventKind.Steam: return StartSteam(true);
            case EventKind.Static: return StartStatic(true);
            case EventKind.Nano:
            case EventKind.Basket:
                ClearEffect(false);
                return StartEffect(k, k == EventKind.Nano ? B.nanoDuration : B.basketDuration);
        }
        return false;
    }

    private bool StartEffect(EventKind kind, float duration)
    {
        if (ActiveEffect.HasValue || GameManager.Instance == null || !GameManager.Instance.IsRunning) return false;
        ActiveEffect = kind;
        EffectRemaining = EffectDuration = duration;
        EffectCue(true);
        return true;
    }

    private float sparkleTimer;
    private bool closedDown;

    /// <summary>Nano / basket start and end: a sound and a burst of the event's colour around each player (they have
    /// nothing else to see); while it lasts a few sparkles keep rising from the players.</summary>
    private void EffectCue(bool start)
    {
        if (!ActiveEffect.HasValue) return;
        var color = EventInfo.Of(ActiveEffect.Value).Color;
        AudioManager.Play(start ? AudioManager.Sfx.Upgrade : AudioManager.Sfx.Beep, start ? 0.8f : 0.5f, start ? 1.4f : 0.8f);
        foreach (var p in PlayerController.All)
            if (p != null) Fx.Burst(p.transform.position + Vector3.up * 0.5f, color, start ? 18 : 10, start ? 3.2f : 2f);
    }

    internal void AdvanceEffect(float dt)
    {
        if (!ActiveEffect.HasValue) return;
        EffectRemaining = Mathf.Max(0f, EffectRemaining - dt);
        sparkleTimer -= dt;
        if (sparkleTimer <= 0f)
        {
            sparkleTimer = 0.7f;
            var color = EventInfo.Of(ActiveEffect.Value).Color;
            foreach (var p in PlayerController.All)
                if (p != null) Fx.Burst(p.transform.position + Vector3.up * 0.6f, color, 3, 1.2f);
        }
        if (EffectRemaining <= 0f) ClearEffect();
    }

    private void ClearEffect(bool cue = true)
    {
        if (cue) EffectCue(false);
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
        if (UpgradeKit.Unused > 0) return null; // one kit at a time, wherever it is (floor, hands, a table)

        int upgradable = 0;
        foreach (var s in stations)
            if (s is MachineStation m && !m.IsUpgraded) upgradable++;
        if (upgradable == 0) return null; // no machine left to use it on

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
            if (!(s is MachineStation m) || m.Room != Room.Back || m.IsBlocked || m.OverclockActive || m.NoPower) continue; // not a machine the power cut stopped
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
            if (s is MachineStation m && m.Kind == MachineKind.Washer && m.Room == Room.Back && !m.IsBlocked && !m.NoPower && (m.IsRunning || force)) pick.Add(m);
        if (pick.Count == 0) return null;
        return FoamBurst.Create(pick[Random.Range(0, pick.Count)]);
    }

    /// <summary>Time stands still - only when there is something to set straight (an order open).</summary>
    public bool StartFocus(bool force = false)
    {
        if (FocusTime.Instance == null || FocusTime.Active || LavenderHaze.Active) return false; // would freeze the reversed controls on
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
