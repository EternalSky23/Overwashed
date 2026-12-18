using System.Collections.Generic;
using System.Text;
using UnityEngine;
using EventKind = RandomEventManager.EventKind;

/// <summary>
/// The whole day, worked out when the round starts (after the players picked the day and 1 / 2 players):
/// every customer (when they come in, which clothes, stained or not, VIP) and every random event (which one, when).
/// During the day OrderManager and RandomEventManager only play it back - they no longer look at how fast the
/// players are, so a slow player simply falls behind.
///
/// How it is made: an "ideal player" (or two) runs the day in a quick simulation before it starts. Their times are
/// the game's own: walking = the real path around the furniture (NavPath) at playerSpeed, plus the door fade;
/// handling, hand work and machine times from the Balance asset; each machine / station holds one cloth (the
/// washers, the rack's places). Customers are let in whenever the ideal players' queued work drops below the day's
/// load curve, so they always have something to do, and none after the ideal players could no longer finish it
/// before closing. A random event costs the ideal players the seconds it typically takes from them.
/// Each order's patience = how long the ideal players took for it x patienceSlack (+ a few seconds), so at 100%
/// effort the day can be done, at less it can't.
/// Endless mode has no plan (its waves keep adapting).
/// </summary>
public sealed class DayPlan
{
    public sealed class Visit
    {
        public float At;          // the customer walks in (Elapsed seconds)
        public readonly List<ClothType> Types = new List<ClothType>();
        public readonly List<bool> Stained = new List<bool>();
        public bool Vip;
        public float Patience;    // seconds from taking the order until the customer comes back
        // the ideal run (for the log)
        public float Accept, Done;
        public int Pay;
    }

    public struct Happening
    {
        public float At;
        public EventKind Kind;
    }

    public readonly List<Visit> Visits = new List<Visit>();
    public readonly List<Happening> Events = new List<Happening>();
    public int Seed, Players;
    public DayConfig Day;
    public float Length;
    /// <summary>Money the ideal players make (every order on time, 3 stars, full tips).</summary>
    public int IdealPay;
    /// <summary>Share of the day the ideal players are busy (0 - 1).</summary>
    public float Busy;

    /// <summary>Today's plan; null in endless mode and free play.</summary>
    public static DayPlan Current { get; private set; }

    private static BalanceConfig B => GameData.Balance;

    // ---------------- tuning ----------------
    private const float Tick = 0.25f;
    private const float WalkIn = 4f;            // a customer walks from the door to the counter
    private const float PatienceSlack = 1.3f;   // orders wait 30% longer than the ideal players needed ...
    private const float PatienceExtra = 12f;    // ... plus this
    private const float VipSlack = 1.15f, VipExtra = 8f;
    /// <summary>Star goals as a share of the ideal pay: 3 stars a little under a perfect day.</summary>
    public static readonly float[] StarShare = { 0f, 0.4f, 0.65f, 0.9f };

    /// <summary>Money for this many stars today (rounded to $10).</summary>
    public int Goal(int stars) => Mathf.Max(10, Round10(IdealPay * StarShare[Mathf.Clamp(stars, 1, 3)]));
    private static int Round10(float v) => Mathf.RoundToInt(v / 10f) * 10;

    /// The shop is never empty for long: MaxGap seconds (1 player; halved for 2) after the last customer the next one
    /// comes even when the ideal players still have plenty queued. Real players can be quicker than the simulated
    /// ones (stopping a machine early, the basket, helpers from the shop ...); they should not stand around.
    private const float MaxGap = 22f;
    private const float FirstVisit = 2f;       // the first customer, after the day's intro
    private const float LastCallBuffer = 8f;   // seconds to spare for the last orders
    private const float MinLoad = 0.6f, MaxLoad = 0.95f; // how busy the ideal players are kept (share of the window)

    /// <summary>Seconds a random event typically takes from a player (walking over, shooing, waiting it out ...);
    /// the good ones (focus time, nano, basket) cost nothing.</summary>
    public static float EventCost(EventKind k)
    {
        switch (k)
        {
            case EventKind.Power: return 8f;     // walk to the breaker, hold E; the back machines stand still meanwhile
            case EventKind.Kid: return 4f;
            case EventKind.Foam: return 5f;
            case EventKind.Lavender: return 4f;
            case EventKind.Steam: return 3f;
            case EventKind.Static: return 2f;
            case EventKind.Overclock: return 3f;
            case EventKind.Kit: return 3f;
        }
        return 0f;
    }

    /// <summary>Make today's plan (a new random one every round). Free play and endless mode: none.</summary>
    public static DayPlan Start()
    {
        var day = GameData.Day;
        if (day == null || day.endless || day.length <= 0f) { Current = null; return null; }
        int seed = System.Environment.TickCount & 0x7fffffff;
        Current = Make(day, GameData.Players, seed);
        Debug.Log(Current.Report(day));
        if (Application.isEditor) Debug.Log(Survey());
        return Current;
    }

    /// <summary>Editor log: every day, 1 and 2 players, 5 plans each - customers, busy share and ideal pay
    /// against the star goals (for balancing the goals).</summary>
    public static string Survey()
    {
        var sb = new StringBuilder("[PLAN] survey: day | players | customers | busy | ideal pay (min-max) | stars (from the average)\n");
        var days = B.days;
        int keepPlayers = GameData.Players;
        for (int d = 0; d < days.Count; d++)
            for (int p = 1; p <= 2; p++)
            {
                GameData.Players = p; // the star goals and order limits follow it
                int min = int.MaxValue, max = 0, cust = 0; float busy = 0f;
                for (int s = 0; s < 5; s++)
                {
                    var plan = Make(days[d], p, 1000 + s);
                    min = Mathf.Min(min, plan.IdealPay); max = Mathf.Max(max, plan.IdealPay);
                    cust += plan.Visits.Count; busy += plan.Busy;
                }
                sb.AppendLine($"[PLAN]   Day {d + 1} | {p}P | {cust / 5f:0.0} | {busy / 5f:P0} | ${min}-${max} | " +
                              $"{Round10((min + max) / 2f * StarShare[1])} / {Round10((min + max) / 2f * StarShare[2])} / {Round10((min + max) / 2f * StarShare[3])}");
            }
        GameData.Players = keepPlayers;
        return sb.ToString();
    }

    // ---------------- the simulation ----------------

    private sealed class SimCloth
    {
        public Visit V;
        public List<ProcessStep> Steps;
        public int Next;            // the step it goes to next (Steps.Count = to the Pickup counter)
        public Vector2 Pos;
        public float ReadyAt;       // free to move on (machine done, hand work done)
        public ProcessStep? Holds;  // the station it sits in
        public bool Done;
        public ClothType Type;
        public bool Stain;
    }

    private sealed class Worker
    {
        public float FreeAt;
        public Vector2 Pos;
        public float BusyTotal;
    }

    /// <summary>The plan for this day and seed.</summary>
    public static DayPlan Make(DayConfig day, int players, int seed)
    {
        var rng = new System.Random(seed);
        var plan = new DayPlan { Day = day, Seed = seed, Players = Mathf.Max(1, players), Length = day.length };
        plan.PlanEvents(day, rng);

        var workers = new List<Worker>();
        for (int i = 0; i < plan.Players; i++) workers.Add(new Worker { Pos = PacingModel.CounterPos });
        var clothes = new List<SimCloth>();
        var holding = new Dictionary<ProcessStep, int>(); // clothes in each kind of station
        var vipAt = new List<float>();
        foreach (var e in plan.Events) if (e.Kind == EventKind.Vip) vipAt.Add(e.At);
        var costs = new List<Happening>();
        foreach (var e in plan.Events) if (EventCost(e.Kind) > 0f) costs.Add(e);
        int nextCost = 0;

        float sinceVisit = 100f;
        bool seenTwo = false, seenThree = false, lastMulti = false;
        float end = day.length;
        // run on until every planned cloth is done (the last ones finish just before closing)
        for (float t = 0f; t < end + 600f; t += Tick)
        {
            // events take their seconds from the player who is free soonest
            while (nextCost < costs.Count && costs[nextCost].At <= t)
            {
                var k = costs[nextCost].Kind;
                Worker w = workers[0];
                foreach (var x in workers) if (x.FreeAt < w.FreeAt) w = x;
                w.FreeAt = Mathf.Max(w.FreeAt, t) + EventCost(k);
                w.BusyTotal += EventCost(k);
                if (k == EventKind.Power)
                    foreach (var c in clothes)
                        if (!c.Done && c.Holds.HasValue && PacingModel.PassiveTime(c.Holds.Value) > 0f && c.ReadyAt > t) c.ReadyAt += EventCost(k);
                nextCost++;
            }

            // a new customer when the ideal players' queued work is below the load curve
            sinceVisit += Tick;
            if (t >= FirstVisit && t < end && sinceVisit >= B.minSpawnGap / plan.Players)
            {
                var v = plan.TryVisit(day, rng, t, clothes, ref seenTwo, ref seenThree, ref lastMulti, vipAt, sinceVisit >= MaxGap / plan.Players);
                if (v != null)
                {
                    sinceVisit = 0f;
                    for (int i = 0; i < v.Types.Count; i++)
                        clothes.Add(new SimCloth
                        {
                            V = v, Type = v.Types[i], Stain = v.Stained[i], Steps = PacingModel.StepsOf(v.Types[i], v.Stained[i]),
                            Pos = PacingModel.CounterPos, ReadyAt = v.Accept,
                        });
                }
            }

            // free players take the next job (Score: VIPs, then what is closest to hand), one that can move on now
            foreach (var w in workers)
            {
                if (w.FreeAt > t) continue;
                SimCloth pick = null;
                foreach (var c in clothes)
                {
                    if (c.Done || c.ReadyAt > t) continue;
                    if (c.Next < c.Steps.Count)
                    {
                        var s = c.Steps[c.Next];
                        holding.TryGetValue(s, out int n);
                        if (n >= PacingModel.Lanes(s)) continue; // that station is full
                    }
                    if (pick == null || Score(w, c) < Score(w, pick)) pick = c;
                }
                if (pick == null) continue;
                float dur = PacingModel.Walk(w.Pos, pick.Pos) + B.handleTime;
                if (pick.Holds.HasValue) { holding[pick.Holds.Value]--; pick.Holds = null; }
                if (pick.Next < pick.Steps.Count)
                {
                    var s = pick.Steps[pick.Next];
                    var at = PacingModel.StationPos(s);
                    dur += PacingModel.Walk(pick.Pos, at) + B.handleTime + PacingModel.ActiveTime(s);
                    pick.Pos = at;
                    pick.Holds = s;
                    holding[s] = holding.TryGetValue(s, out int n) ? n + 1 : 1;
                    pick.ReadyAt = t + dur + PacingModel.PassiveTime(s);
                    pick.Next++;
                }
                else
                {
                    // bagged at Pack: onto the Pickup counter, paid
                    dur += PacingModel.Walk(pick.Pos, PacingModel.PickupPos) + B.handleTime;
                    pick.Done = true;
                    pick.ReadyAt = t + dur;
                    bool all = true;
                    float last = 0f;
                    foreach (var c in clothes) if (c.V == pick.V) { all &= c.Done; last = Mathf.Max(last, c.ReadyAt); }
                    if (all) pick.V.Done = last;
                }
                w.Pos = pick.Done ? PacingModel.PickupPos : pick.Pos;
                w.FreeAt = t + dur;
                w.BusyTotal += dur;
            }

            if (t >= end)
            {
                bool left = false;
                foreach (var c in clothes) if (!c.Done) { left = true; break; }
                if (!left) break;
            }
        }

        // patience from the ideal run; pay as if everything went right (only what the ideal players finish by closing)
        float busy = 0f;
        foreach (var w in workers) busy += w.BusyTotal;
        plan.Busy = Mathf.Clamp01(busy / (plan.Players * Mathf.Max(1f, day.length)));
        var done = new List<Visit>(plan.Visits);
        done.Sort((a, b) => a.Done.CompareTo(b.Done));
        int streak = 0;
        foreach (var v in done)
        {
            // (never done in the run - should not happen: patience from the order on its own)
            float took = v.Done > 0f ? Mathf.Max(1f, v.Done - v.Accept) : plan.Alone(v) * 2f;
            v.Patience = v.Vip ? took * VipSlack + VipExtra : took * PatienceSlack + PatienceExtra;
            if (v.Done > day.length) continue; // not done by the ideal players before closing: no pay in the ideal day
            int sum = 0;
            foreach (var t in v.Types) sum += GameData.Cloth(t).profit;
            float pay = sum * (v.Vip ? 2f : 1f) * (1f + OrderManager.MultiBonus(v.Types.Count));
            pay *= 1f + OrderManager.TipRate(streak);
            streak++;
            v.Pay = Mathf.RoundToInt(pay);
            plan.IdealPay += v.Pay;
        }
        return plan;
    }

    /// <summary>Which job a free player takes: VIPs first, then the one closest to hand (carry on with the cloth
    /// just put down, take the next one at the same machine ...), older orders a little before newer ones -
    /// the way a good player works, not strictly one order after the other.</summary>
    private static float Score(Worker w, SimCloth c) =>
        (c.V.Vip ? -1000f : 0f) + PacingModel.Walk(w.Pos, c.Pos) + 0.08f * c.V.Accept;

    /// <summary>A customer at time t, if the ideal players have room for one and could still finish it today.</summary>
    private Visit TryVisit(DayConfig day, System.Random rng, float t, List<SimCloth> clothes,
        ref bool seenTwo, ref bool seenThree, ref bool lastMulti, List<float> vipAt, bool overdue)
    {
        // queued work of the ideal players and the orders going on
        float backlog = 0f;
        var open = new HashSet<Visit>();
        int openMulti = 0;
        foreach (var c in clothes)
        {
            if (c.Done) continue;
            if (open.Add(c.V) && c.V.Types.Count > 1) openMulti++;
            var e = PacingModel.For(c.Type, c.Stain);
            backlog += e.Busy * (1f - (float)c.Next / (c.Steps.Count + 1));
        }
        if (!overdue && open.Count >= Mathf.RoundToInt(B.maxActiveOrders * GameData.CustomerScale)) return null;
        backlog /= Players;

        // the next customer is drawn once and waits until they fit (drawing again every tick would favour the small,
        // quick orders); only one that can no longer be done before closing is drawn again
        // (drawn again too when 2 or 3 clothes a customer just opened: the first such customer comes right away)
        if (next != null && OpenAt(day, t) > nextOpen) next = null;
        if (next == null) { next = Draw(day, rng, t, seenTwo, seenThree, lastMulti, openMulti); nextOpen = OpenAt(day, t); }
        var est = PacingModel.For(next.Types[0], next.Stained[0]);
        int count = next.Types.Count;
        float load = Mathf.Clamp(PacingModel.TargetLoad(t, day), MinLoad, MaxLoad);
        if (!overdue && backlog + est.Busy * count * 0.5f / Players > load * B.capacityWindow) return null;
        // last call: the order on its own still fits before closing. Customers keep coming to the end; whether the
        // ideal players also get the last ones done (with the work already queued) only decides if they count in
        // IdealPay - a player faster than the ideal ones still has something to do.
        if (t + WalkIn + Alone(next) + LastCallBuffer > day.length) { next = null; return null; }

        var v = next;
        next = null;
        v.At = t;
        v.Accept = t + WalkIn;
        if (vipAt.Count > 0 && vipAt[0] <= t) { v.Vip = true; vipAt.RemoveAt(0); }
        if (count == 2) seenTwo = true;
        if (count == 3) seenThree = true;
        lastMulti = count > 1;
        Visits.Add(v);
        return v;
    }

    private Visit next; // the customer drawn for the next visit
    private int nextOpen; // how many clothes a customer could bring when it was drawn

    private static int OpenAt(DayConfig day, float t) =>
        day.threeClothFrom >= 0f && t >= day.threeClothFrom ? 3 : day.twoClothFrom >= 0f && t >= day.twoClothFrom ? 2 : 1;

    private Visit Draw(DayConfig day, System.Random rng, float t, bool seenTwo, bool seenThree, bool lastMulti, int openMulti)
    {
        var v = new Visit();
        int count = PickCount(day, rng, t, seenTwo, seenThree, lastMulti, openMulti);
        for (int i = 0; i < count; i++)
        {
            var type = PickType(day, rng, t);
            v.Types.Add(type);
            v.Stained.Add(rng.NextDouble() < GameData.Cloth(type).stainChance);
        }
        return v;
    }

    /// <summary>Seconds the order takes on its own (shared between the players, plus its machine time).</summary>
    private float Alone(Visit v)
    {
        var est = PacingModel.For(v.Types[0], v.Stained[0]);
        return est.Busy * v.Types.Count / Players + est.Passive;
    }

    private static ClothType PickType(DayConfig day, System.Random rng, float t)
    {
        float total = 0f;
        var pool = new List<ClothData>();
        foreach (var ct in GameData.AllTypes())
        {
            float from = day.From(ct);
            if (from < 0f || from > t) continue;
            var d = GameData.Cloth(ct);
            pool.Add(d); total += d.weight;
        }
        if (pool.Count == 0) return ClothType.TShirt;
        double r = rng.NextDouble() * total;
        foreach (var d in pool) { r -= d.weight; if (r <= 0) return d.type; }
        return pool[pool.Count - 1].type;
    }

    /// <summary>1, 2 or 3 clothes - the same rules as before: the first customer after 2 (3) clothes open brings 2 (3);
    /// then random, never two of several in a row, at most 2 of them going on.</summary>
    private static int PickCount(DayConfig day, System.Random rng, float t, bool seenTwo, bool seenThree, bool lastMulti, int openMulti)
    {
        int open = OpenAt(day, t);
        if (open <= 1) return 1;
        if (open >= 3 && !seenThree) return 3;
        if (!seenTwo) return 2;
        if (lastMulti || openMulti >= 2) return 1;
        double r = rng.NextDouble();
        if (open >= 3 && r < B.threeClothChance) return 3;
        if (r < (open >= 3 ? B.threeClothChance : 0f) + B.twoClothChance) return 2;
        return 1;
    }

    // ---------------- the random events ----------------

    /// <summary>day.eventCount events spread over the day (none in the first 20 s or the last 30 s), each one drawn
    /// like the director did: base weight x freshness (one that has not come yet today is likelier).</summary>
    private void PlanEvents(DayConfig day, System.Random rng)
    {
        var kinds = new List<EventKind>();
        foreach (EventKind k in System.Enum.GetValues(typeof(EventKind))) if (day.Allows(k)) kinds.Add(k);
        int n = kinds.Count == 0 ? 0 : Mathf.Max(0, day.eventCount);
        if (n == 0) return;
        float from = 20f, to = Mathf.Max(from + 10f, day.length - 30f);
        float slot = (to - from) / n;
        var times = new Dictionary<EventKind, int>();
        for (int i = 0; i < n; i++)
        {
            float at = from + slot * (i + 0.5f) + (float)(rng.NextDouble() - 0.5) * slot * 0.5f;
            float sum = 0f;
            var w = new List<float>();
            foreach (var k in kinds)
            {
                times.TryGetValue(k, out int seen);
                float fresh = seen == 0 ? B.eventUnseenBonus : Mathf.Pow(B.eventRepeatFactor, seen);
                var bw = RandomEventManager.WeightOf(k);
                float x = (bw != null ? Mathf.Max(0f, bw.weight) : 1f) * fresh;
                w.Add(x); sum += x;
            }
            double r = rng.NextDouble() * sum;
            int pick = 0;
            for (; pick < kinds.Count - 1; pick++) { r -= w[pick]; if (r <= 0) break; }
            var kind = kinds[pick];
            times[kind] = times.TryGetValue(kind, out int c) ? c + 1 : 1;
            Events.Add(new Happening { At = at, Kind = kind });
        }
    }

    // ---------------- log ----------------

    public string Report(DayConfig day)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[PLAN] {day.title}, {Players}P, seed {Seed}: {Visits.Count} customers, {Events.Count} events, " +
                      $"ideal players busy {Busy:P0}, ideal pay ${IdealPay} " +
                      $"(stars at ${Goal(1)} / ${Goal(2)} / ${Goal(3)})");
        foreach (var e in Events) sb.AppendLine($"[PLAN]   event {e.At,5:0}s {e.Kind}");
        foreach (var v in Visits)
        {
            var what = new StringBuilder();
            for (int i = 0; i < v.Types.Count; i++) what.Append(i > 0 ? "+" : "").Append(v.Types[i]).Append(v.Stained[i] ? "*" : "");
            sb.AppendLine($"[PLAN]   {v.At,5:0}s {what}{(v.Vip ? " VIP" : "")}  ideal done {v.Done,5:0}s  patience {v.Patience,4:0}s  ${v.Pay}");
        }
        return sb.ToString();
    }
}
