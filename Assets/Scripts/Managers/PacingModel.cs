using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Professor's feedback: like Overcooked, the game must KNOW how long an order takes.
///
/// For every cloth type the model walks the real route through the shop
///   counter (front desk) → door → station of step 1 → station of step 2 → ... → door → counter
/// and adds up
///   - walking   = distance × pathFactor / playerSpeed      (+ doorTime for every door)
///   - handling  = handleTime for every pick up / put down
///   - active    = the hand work (stain, scrubbing, ironing, folding)
///   - passive   = machine time (washer, dryer, dry cleaner, rack) – the player is free meanwhile
///
/// busy time  = walking + handling + active   (how much of the PLAYER the order costs)
/// lead time  = busy + passive                (fastest possible time from drop-off to pick-up)
/// patience   = lead × patienceFactor + patienceBuffer
///
/// The OrderManager (director) compares the busy time of all open orders with the wanted load of the
/// current phase of the round and only lets a new customer in when the player has room for it.
/// See docs/Balancing.md.
/// </summary>
public static class PacingModel
{
    private static readonly Dictionary<ProcessStep, Vector2> stationPos = new Dictionary<ProcessStep, Vector2>();
    private static readonly Dictionary<ProcessStep, int> lanes = new Dictionary<ProcessStep, int>();
    private static Vector2 counterPos = RoomManager.Front(0f, -0.5f);
    private static Vector2 pickupPos = RoomManager.Front(5.4f, -0.5f);

    public struct Estimate
    {
        public float Walk, Handle, Active, Passive;
        public float Busy => Walk + Handle + Active;
        public float Lead => Busy + Passive;
    }

    public static void SetCounter(Vector2 p) { counterPos = p; pathCache.Clear(); }
    public static void SetPickup(Vector2 p) => pickupPos = p;
    public static void SetStation(ProcessStep step, Vector2 p) => stationPos[step] = p;
    /// <summary>How many clothes this machine step can run at once (2 washers, 1 dryer, the rack's places...).</summary>
    public static void SetLanes(ProcessStep step, int n) => lanes[step] = Mathf.Max(1, n);
    public static int Lanes(ProcessStep step) => lanes.TryGetValue(step, out var n) ? n : 1;

    public static List<ProcessStep> StepsOf(ClothType type, bool stained)
    {
        var steps = new List<ProcessStep>();
        if (stained) steps.Add(ProcessStep.StainRemoval);
        steps.AddRange(GameData.Cloth(type).procedure);
        return steps;
    }

    /// <summary>
    /// Machine time of an order of several clothes. The machines run side by side, so it is the longest cloth's
    /// machine time - but there are only so many of each machine: when more clothes need one kind than there are
    /// of it, they queue. Added: the most such extra rounds of any one machine kind (3 T-shirts, 1 dryer: two more
    /// dryer runs; 3 clothes on 2 washers: one more wash; the bigger of the two counts, the queues overlap).
    /// </summary>
    public static float SharedPassive(IList<ClothType> types, IList<bool> stained)
    {
        float longest = 0f;
        var count = new Dictionary<ProcessStep, int>();
        for (int i = 0; i < types.Count; i++)
        {
            float own = 0f;
            foreach (var s in StepsOf(types[i], stained[i]))
            {
                float t = PassiveTime(s);
                if (t <= 0f) continue;
                own += t;
                count[s] = count.TryGetValue(s, out var n) ? n + 1 : 1;
            }
            longest = Mathf.Max(longest, own);
        }
        float extra = 0f;
        foreach (var kv in count)
        {
            int rounds = Mathf.CeilToInt(kv.Value / (float)Lanes(kv.Key));
            extra = Mathf.Max(extra, (rounds - 1) * PassiveTime(kv.Key));
        }
        return longest + extra;
    }

    private static BalanceConfig B => GameData.Balance;

    /// <summary>Active (hands-on) seconds of a step.</summary>
    public static float ActiveTime(ProcessStep step)
    {
        switch (step)
        {
            case ProcessStep.StainRemoval: return B.stainRemoveTime;
            case ProcessStep.HandWash: return (1f / Mathf.Max(0.01f, B.scrubPerPress)) / Mathf.Max(1f, B.assumedPressesPerSecond);
            case ProcessStep.Iron: return B.ironFillTime * (B.ironZoneMin + B.ironZoneMax) * 0.5f;
            case ProcessStep.Fold: return B.foldTime + B.returnBagTime; // fold, then bag
        }
        return 0f;
    }

    /// <summary>Passive (machine) seconds of a step.</summary>
    public static float PassiveTime(ProcessStep step)
    {
        switch (step)
        {
            case ProcessStep.MachineWash: return B.washerTime;
            case ProcessStep.MachineDry: return B.dryerTime;
            case ProcessStep.DryClean: return B.dryCleanTime;
            case ProcessStep.AirDry: return B.airDryTime;
        }
        return 0f;
    }

    // walking distances on the real floor plan (NavPath), worked out once per pair of spots
    private static readonly Dictionary<(Vector2, Vector2), float> pathCache = new Dictionary<(Vector2, Vector2), float>();

    private static float Path(Vector2 a, Vector2 b)
    {
        if (pathCache.TryGetValue((a, b), out float d)) return d;
        if (pathCache.Count == 0) Physics2D.SyncTransforms(); // stations placed this frame: let the casts see them
        d = NavPath.PathLength(a, b);
        pathCache[(a, b)] = d;
        return d;
    }

    /// <summary>Seconds a player walks from a to b: the real path around the furniture at playerSpeed, and through
    /// the door between the rooms (a !92 door, appear at the other door !92 b, plus the fade).</summary>
    public static float Walk(Vector2 a, Vector2 b)
    {
        float speed = Mathf.Max(0.1f, B.playerSpeed);
        var ra = RoomManager.RoomOf(a);
        if (ra == RoomManager.RoomOf(b)) return Path(a, b) / speed;
        var rb = RoomManager.Other(ra);
        return (Path(a, RoomManager.DoorOf(ra)) + Path(RoomManager.ArriveOf(rb), b)) / speed + B.doorTime;
    }

    public static Vector2 CounterPos => counterPos;
    public static Vector2 PickupPos => pickupPos;
    public static Vector2 StationPos(ProcessStep s) => PosOf(s);

    private static Vector2 PosOf(ProcessStep step) => stationPos.TryGetValue(step, out var p) ? p : Vector2.zero;

    public static Estimate For(ClothType type, bool stained)
    {
        var e = new Estimate();
        var steps = StepsOf(type, stained);

        Vector2 at = counterPos;
        e.Handle += B.handleTime; // pick up from the counter
        foreach (var s in steps)
        {
            Vector2 p = PosOf(s);
            e.Walk += Walk(at, p);
            at = p;
            e.Handle += 2f * B.handleTime; // put down + pick up again
            e.Active += ActiveTime(s);
            e.Passive += PassiveTime(s);
        }
        e.Walk += Walk(at, pickupPos); // bagged at Pack, onto the Pickup counter
        e.Handle += B.handleTime; // hand it over
        return e;
    }

    /// <param name="clothes">clothes in the order: each one after the first adds multiClothPatience</param>
    public static float Patience(Estimate e, bool vip, float patienceBonus, int clothes = 1)
    {
        float p = e.Lead * B.patienceFactor * (1f + patienceBonus) + B.patienceBuffer;
        p *= 1f + B.multiClothPatience * Mathf.Max(0, clothes - 1);
        if (vip) p *= 0.75f;
        return p;
    }

    // ---------------- load curve ----------------

    /// <summary>The load curve is written for a round of Balance.roundLength; a shorter day runs through all of it.</summary>
    public static BalanceConfig.LoadPhase PhaseAt(float elapsed) => PhaseAt(elapsed, GameData.Day);

    public static BalanceConfig.LoadPhase PhaseAt(float elapsed, DayConfig day)
    {
        if (day != null && day.endless) return day.WaveAt(elapsed);
        if (day != null && day.length > 0f) elapsed *= B.roundLength / day.length;
        BalanceConfig.LoadPhase cur = null;
        foreach (var ph in B.loadCurve)
        {
            if (ph.from <= elapsed && (cur == null || ph.from >= cur.from)) cur = ph;
        }
        return cur ?? new BalanceConfig.LoadPhase { name = "Open", from = 0f, load = 0.5f };
    }

    public static float TargetLoad(float elapsed) => TargetLoad(elapsed, GameData.Day);
    public static float TargetLoad(float elapsed, DayConfig day) => PhaseAt(elapsed, day).load * (day != null ? day.loadScale : 1f);

    public static bool IsRush(BalanceConfig.LoadPhase ph) => ph != null && ph.name.ToLower().Contains("rush");

    // ---------------- report ----------------

    /// <summary>Table printed to the log at round start (also copied to docs/Balancing.md).</summary>
    public static string Report()
    {
        var sb = new StringBuilder();
        sb.AppendLine("[PACING] cloth      | stain | walk  handle active | busy  | machines | lead  | patience | pay");
        foreach (var t in GameData.AllTypes())
        {
            foreach (bool st in new[] { false, true })
            {
                if (st && GameData.Cloth(t).stainChance <= 0f) continue;
                var e = For(t, st);
                sb.AppendLine(string.Format("[PACING] {0,-10} | {1,-5} | {2,5:0.0} {3,5:0.0} {4,6:0.0} | {5,5:0.0} | {6,8:0.0} | {7,5:0.0} | {8,8:0.0} | ${9}",
                    t, st ? "yes" : "no", e.Walk, e.Handle, e.Active, e.Busy, e.Passive, e.Lead, Patience(e, false, 0f), GameData.Cloth(t).profit));
            }
        }
        sb.AppendLine($"[PACING] capacity window {B.capacityWindow}s, max orders {B.maxActiveOrders}, min gap {B.minSpawnGap}s");
        foreach (var ph in B.loadCurve)
        {
            sb.AppendLine($"[PACING] phase {ph.name,-13} from {ph.from,4:0}s  target load {ph.load:0.00}  => ~{ph.load * B.capacityWindow:0}s of player work queued");
        }
        return sb.ToString();
    }
}
