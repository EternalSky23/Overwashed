using System.Collections.Generic;
using UnityEngine;

/// <summary>One customer order = one piece of cloth to process and return.</summary>
public class Order
{
    public int Id;
    public ClothBase Cloth;
    public ClothType Type;
    public bool Stained;
    public bool Vip;
    public Customer Customer;

    public float TimeLeft;
    public float TotalTime;
    /// <summary>Patience ran out: the customer still waits a bit, but pays less.</summary>
    public bool Late;
    public bool Expired;
    /// <summary>Delivered, expired or ruined.</summary>
    public bool Closed;

    // pacing
    public PacingModel.Estimate Estimate;
    public float SpawnTime;
    public float QueueAtSpawn;
}

/// <summary>
/// 接單系統 + order director.
///
/// Orders are no longer thrown at the player at random intervals. Every frame the director computes
///   backlog  = remaining busy-time of all open orders (PacingModel)
///   capacity = wanted load of the current phase × capacityWindow × player pace
/// and a customer only walks in when backlog + half of the next order still fits in the capacity.
/// The load curve has calm phases and announced rush hours. The player pace is measured from real
/// deliveries (expected / actual time) so a fast player gets more, a struggling player less.
///
/// Customer patience comes from the lead time of THAT order (PacingModel.Patience).
/// When it runs out the customer is "late" (waits a bit longer, pays lateMultiplier), then leaves.
/// </summary>
public class OrderManager : MonoBehaviour
{
    public static OrderManager Instance { get; private set; }

    public readonly List<Order> ActiveOrders = new List<Order>();

    /// <summary>Turn off automatic orders (used by the scripted playtest).</summary>
    public bool AutoSpawn { get; set; } = true;

    /// <summary>Measured player speed (1 = as the model expects). 0.7 – 1.4.</summary>
    public float Pace { get; private set; } = 1f;
    /// <summary>Busy seconds of all open orders.</summary>
    public float Backlog { get; private set; }
    /// <summary>Backlog / capacity of the window (0 = idle, 1 = exactly at the wanted maximum).</summary>
    public float Load { get; private set; }
    public BalanceConfig.LoadPhase Phase { get; private set; }
    /// <summary>Extra customer patience (coffee corner).</summary>
    public float PatienceBonus { get; set; }

    private CounterStation counter;
    private float sinceSpawn = 100f;
    private float firstDelay = 2f;
    private int nextId = 1;
    private ClothType nextType;
    private bool nextStained;
    private readonly List<float> paceSamples = new List<float>();

    private static BalanceConfig B => GameData.Balance;
    private float Elapsed => GameManager.Instance != null ? GameManager.Instance.Elapsed : 0f;

    public void Init(CounterStation counterStation)
    {
        Instance = this;
        counter = counterStation;
        PacingModel.SetCounter(counterStation.transform.position);
        ChooseNext();
        Debug.Log(PacingModel.Report());
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning) return;
        float dt = Time.deltaTime;

        UpdatePhase();
        UpdateLoad();

        sinceSpawn += dt;
        firstDelay -= dt;
        if (AutoSpawn && firstDelay <= 0f && ShouldSpawn()) SpawnOrder(nextType, nextStained);

        for (int i = ActiveOrders.Count - 1; i >= 0; i--)
        {
            var o = ActiveOrders[i];
            o.TimeLeft -= dt;
            if (o.TimeLeft > 0f) continue;
            if (!o.Late)
            {
                o.Late = true;
                o.TimeLeft = o.TotalTime * B.lateGraceFraction;
                HUD.Toast($"The {o.Type} customer is getting angry! Late = only {Mathf.RoundToInt(B.lateMultiplier * 100)}% pay.", HUD.Warn);
                AudioManager.Play(AudioManager.Sfx.Kid, 0.5f, 1f);
            }
            else
            {
                Expire(o);
            }
        }
    }

    private void UpdatePhase()
    {
        var ph = PacingModel.PhaseAt(Elapsed);
        if (ph == Phase) return;
        bool first = Phase == null;
        Phase = ph;
        if (first) return;
        if (PacingModel.IsRush(ph))
        {
            HUD.Banner(ph.name.ToUpper() + "!", HUD.Warn);
            HUD.Toast($"{ph.name}: more customers are coming!", HUD.Warn);
        }
        else
        {
            HUD.Banner(ph.name, HUD.Info);
        }
    }

    private void UpdateLoad()
    {
        float sum = 0f;
        foreach (var o in ActiveOrders) sum += RemainingBusy(o);
        Backlog = sum;
        Load = Backlog / Mathf.Max(1f, B.capacityWindow * Pace);
    }

    /// <summary>Remaining player work of an order (busy time × share of steps left, + repairs).</summary>
    public static float RemainingBusy(Order o)
    {
        if (o.Cloth == null) return 0f;
        var c = o.Cloth;
        int total = c.GetProcedure().Length + (o.Stained ? 1 : 0);
        int done = c.StepIndex + (o.Stained && !c.IsStained ? 1 : 0);
        float left = c.IsFinished ? 0.15f : 1f - (float)done / Mathf.Max(1, total);
        float busy = o.Estimate.Busy * left;
        if (c.NeedsRepair) busy += B.repairTime + 6f; // walk to the bench and back
        return busy;
    }

    private bool ShouldSpawn()
    {
        if (sinceSpawn < B.minSpawnGap) return false;
        if (ActiveOrders.Count >= B.maxActiveOrders) return false;
        if (counter == null) return false;
        int pendingDropOffs = 0;
        foreach (var o in ActiveOrders) if (o.Cloth != null && o.Customer != null && o.Cloth.transform.parent == o.Customer.transform) pendingDropOffs++;
        if (counter.FreeSlotCount() - pendingDropOffs <= 0) return false;
        if (ActiveOrders.Count == 0) return true; // never leave the player idle
        var est = PacingModel.For(nextType, nextStained);
        float capacity = PacingModel.TargetLoad(Elapsed) * B.capacityWindow * Pace;
        return Backlog + est.Busy * 0.5f <= capacity;
    }

    private void ChooseNext()
    {
        float total = 0f;
        var pool = new List<ClothData>();
        foreach (var t in GameData.AllTypes())
        {
            var d = GameData.Cloth(t);
            if (d.unlockAfter <= Elapsed) { pool.Add(d); total += d.weight; }
        }
        float r = Random.value * total;
        nextType = pool.Count > 0 ? pool[0].type : ClothType.TShirt;
        foreach (var d in pool)
        {
            r -= d.weight;
            if (r <= 0f) { nextType = d.type; break; }
        }
        nextStained = Random.value < GameData.Cloth(nextType).stainChance;
    }

    public Order SpawnOrder(ClothType? forcedType = null, bool? forcedStain = null, Station placeAt = null, bool vip = false)
    {
        var type = forcedType ?? nextType;
        var go = new GameObject("Cloth_" + type);
        ClothBase cloth;
        switch (type)
        {
            case ClothType.Shirt: cloth = go.AddComponent<Shirt>(); break;
            case ClothType.Sweater: cloth = go.AddComponent<Sweater>(); break;
            case ClothType.Suit: cloth = go.AddComponent<Suit>(); break;
            default: cloth = go.AddComponent<TShirt>(); break;
        }

        bool stained = forcedStain ?? (forcedType == null ? nextStained : Random.value < GameData.Cloth(type).stainChance);
        cloth.SetStained(stained);
        stained = cloth.IsStained;

        var est = PacingModel.For(type, stained);
        var order = new Order
        {
            Id = nextId++,
            Cloth = cloth,
            Type = type,
            Stained = stained,
            Vip = vip,
            Estimate = est,
            TotalTime = PacingModel.Patience(est, vip, PatienceBonus),
            SpawnTime = Elapsed,
            QueueAtSpawn = Backlog,
        };
        order.TimeLeft = order.TotalTime;
        cloth.Order = order;
        cloth.OnBroken += HandleBroken;
        cloth.OnDefect += HandleDefect;

        ActiveOrders.Add(order);
        sinceSpawn = 0f;
        ChooseNext();
        UpdateLoad();

        if (placeAt != null)
        {
            placeAt.ForcePlace(cloth);
            if (placeAt == counter) Customer.Spawn(order, counter, false);
        }
        else if (counter != null)
        {
            Customer.Spawn(order, counter, true);
        }

        AudioManager.Play(AudioManager.Sfx.Order, 0.6f, 1.5f);
        HUD.NewOrder(order);
        return order;
    }

    /// <summary>Money for a delivered order: profit × stars × late × VIP.</summary>
    public static int Payout(Order o, ClothBase cloth, out string detail)
    {
        float mult = B.starPayout[Mathf.Clamp(cloth.Stars, 0, B.starPayout.Length - 1)];
        detail = cloth.Stars < ClothBase.MaxStars ? $" ({cloth.Stars}★)" : "";
        if (o.Late) { mult *= B.lateMultiplier; detail += " late"; }
        if (o.Vip) { mult *= 2f; detail += " VIP x2"; }
        return Mathf.RoundToInt(cloth.Profit * mult);
    }

    public void Deliver(ClothBase cloth, Vector3 at)
    {
        var order = cloth.Order;
        if (order != null && ActiveOrders.Contains(order))
        {
            int cash = Payout(order, cloth, out string detail);
            int score = Mathf.RoundToInt(cloth.ScoreGain * (cash / (float)Mathf.Max(1, cloth.Profit)));
            cloth.Deliver(cash, score);
            if (order.Late && GameManager.Instance != null) GameManager.Instance.LateDeliveries++;
            AudioManager.Play(AudioManager.Sfx.Deliver, 0.9f, 2f);
            order.Closed = true;
            ActiveOrders.Remove(order);
            HUD.Toast($"{cloth.DisplayName} delivered! +${cash}{detail}", HUD.Good);
            FloatingText.Spawn(at + Vector3.up * 0.5f, $"+${cash}", HUD.Good);
            Fx.Burst(at + Vector3.up * 0.3f, new Color(1f, 0.85f, 0.3f), 14, 3f);
            RecordPace(order);
            // the packed cloth stays on the counter until its customer comes over and picks it up
            if (order.Customer != null && counter != null && counter.PlaceForPickup(cloth))
            {
                order.Customer.Served(cloth);
                return;
            }
            if (order.Customer != null) order.Customer.Served(null);
        }
        else
        {
            HUD.Toast("No customer is waiting for this anymore.", HUD.Warn);
        }
        Destroy(cloth.gameObject);
    }

    private void RecordPace(Order o)
    {
        float actual = Mathf.Max(1f, Elapsed - o.SpawnTime);
        float expected = o.Estimate.Lead + o.QueueAtSpawn;
        float ratio = Mathf.Clamp(expected / actual, 0.7f, 1.4f);
        paceSamples.Add(actual / Mathf.Max(1f, o.Estimate.Lead));
        Pace = Mathf.Clamp(Mathf.Lerp(Pace, ratio, 0.3f), 0.7f, 1.4f);
        Debug.Log($"[PACING] order #{o.Id} {o.Type}: expected {expected:0.0}s (lead {o.Estimate.Lead:0.0} + queue {o.QueueAtSpawn:0.0}), actual {actual:0.0}s → pace {Pace:0.00}");
    }

    /// <summary>Average real time / model lead time over the round (for the result screen).</summary>
    public float AverageLeadRatio()
    {
        if (paceSamples.Count == 0) return 0f;
        float s = 0f;
        foreach (var v in paceSamples) s += v;
        return s / paceSamples.Count;
    }

    private void Expire(Order o)
    {
        o.Expired = true;
        o.Closed = true;
        ActiveOrders.Remove(o);
        if (GameManager.Instance != null) GameManager.Instance.OrdersExpired++;
        var cloth = o.Cloth;
        bool carried = cloth != null && o.Customer != null && cloth.transform.parent == o.Customer.transform;
        if (o.Customer != null) o.Customer.Leave(false);
        if (cloth != null && !carried && !cloth.IsBroken)
        {
            cloth.Order = null;
            cloth.OnBroken -= HandleBroken;
            cloth.Break($"The {cloth.DisplayName} customer left angry!");
            AudioManager.Play(AudioManager.Sfx.Ruined, 0.8f, 1.5f);
            HUD.Toast(cloth.BrokenReason + $"  -${cloth.Compensate}  (throw it away)", HUD.Bad);
            FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, $"-${cloth.Compensate}", HUD.Bad);
        }
        else if (carried)
        {
            HUD.Toast("A customer could not even drop off their clothes and left!", HUD.Bad);
        }
    }

    private void HandleDefect(ClothBase cloth)
    {
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.6f, 1.5f, 0.1f);
        HUD.Toast($"{cloth.DefectReason}  -1★  Fix it at the Repair Bench!", HUD.Warn);
        FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, "-1★ " + ClothBase.DefectName(cloth.CurrentDefect), HUD.Warn);
        Fx.Smoke(cloth.transform.position, 6);
    }

    private void HandleBroken(ClothBase cloth)
    {
        var order = cloth.Order;
        if (order != null)
        {
            order.Closed = true;
            ActiveOrders.Remove(order);
            if (order.Customer != null) order.Customer.Leave(false);
        }
        if (GameManager.Instance != null) GameManager.Instance.ClothesRuined++;
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.8f, 1.5f);
        HUD.Toast(cloth.BrokenReason + $"  -${cloth.Compensate}", HUD.Bad);
        FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, $"-${cloth.Compensate}", HUD.Bad);
    }
}
