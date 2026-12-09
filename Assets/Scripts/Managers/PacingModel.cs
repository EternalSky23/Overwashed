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
    private static Vector2 counterPos = RoomManager.Front(0f, -0.5f);

    public struct Estimate
    {
        public float Walk, Handle, Active, Passive;
        public float Busy => Walk + Handle + Active;
        public float Lead => Busy + Passive;
    }

    public static void SetCounter(Vector2 p) => counterPos = p;
    public static void SetStation(ProcessStep step, Vector2 p) => stationPos[step] = p;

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

    private static float Walk(Vector2 a, Vector2 b)
    {
        float d = Vector2.Distance(a, b) * B.pathFactor / Mathf.Max(0.1f, B.playerSpeed);
        if (RoomManager.RoomOf(a) != RoomManager.RoomOf(b))
        {
            // through the door: a → door, appear at the other door → b
            var ra = RoomManager.RoomOf(a);
            var rb = RoomManager.Other(ra);
            d = (Vector2.Distance(a, RoomManager.DoorOf(ra)) + Vector2.Distance(RoomManager.ArriveOf(rb), b))
                * B.pathFactor / Mathf.Max(0.1f, B.playerSpeed) + B.doorTime;
        }
        return d;
    }

    private static Vector2 PosOf(ProcessStep step) => stationPos.TryGetValue(step, out var p) ? p : Vector2.zero;

    public static Estimate For(ClothType type, bool stained)
    {
        var e = new Estimate();
        var steps = new List<ProcessStep>();
        if (stained) steps.Add(ProcessStep.StainRemoval);
        steps.AddRange(GameData.Cloth(type).procedure);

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
        e.Walk += Walk(at, counterPos);
        e.Handle += B.handleTime; // hand it over
        return e;
    }

    public static float Patience(Estimate e, bool vip, float patienceBonus)
    {
        float p = e.Lead * B.patienceFactor * (1f + patienceBonus) + B.patienceBuffer;
        if (vip) p *= 0.75f;
        return p;
    }

    // ---------------- load curve ----------------

    public static BalanceConfig.LoadPhase PhaseAt(float elapsed)
    {
        BalanceConfig.LoadPhase cur = null;
        foreach (var ph in B.loadCurve)
        {
            if (ph.from <= elapsed && (cur == null || ph.from >= cur.from)) cur = ph;
        }
        return cur ?? new BalanceConfig.LoadPhase { name = "Open", from = 0f, load = 0.5f };
    }

    public static float TargetLoad(float elapsed) => PhaseAt(elapsed).load;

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
