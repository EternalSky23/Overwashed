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

    /// <summary>Still in line at the counter, the order has not been taken yet.</summary>
    public bool Queued;
    /// <summary>Seconds left before a queued customer gives up and leaves.</summary>
    public float QueueLeft;
    /// <summary>Townsfolk character of the customer (the same person comes back for the clothes).</summary>
    public string Character;

    /// <summary>Taken order: seconds until the customer comes back (pickup time).
    /// Late: seconds the customer still waits at the counter.</summary>
    public float TimeLeft;
    public float TotalTime;
    /// <summary>The customer came back and the cloth is not ready: they wait, and pay less.</summary>
    public bool Late;
    /// <summary>Waited longer than pickupWait: still waits (nobody leaves without their clothes), pays even less.</summary>
    public bool Furious;
    /// <summary>Handed over (finished, returned unfinished or ruined), or the customer gave up in the drop-off line.</summary>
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
/// Flow: a customer queues at the counter (queuePatience) -> the player takes the order (E) -> the customer leaves
/// and comes back at the pickup time = PacingModel.Patience (lead time of THAT order). A cloth delivered earlier
/// waits on the counter and the customer comes within readyNotice seconds. Back and not ready: they queue at the
/// Pickup counter ("late", pays lateMultiplier); after pickupWait seconds they are furious (furiousMultiplier) but
/// still wait. Nothing is ever thrown away: a ruined cloth, or one the player gives up on, is bagged at the Pack
/// station and handed back at the Pickup counter, and the customer is paid compensation when they collect it.
/// </summary>
public class OrderManager : MonoBehaviour
{
    public static OrderManager Instance { get; private set; }

    public readonly List<Order> ActiveOrders = new List<Order>();
    /// <summary>Delivered (paid) orders whose customer has not picked the cloth up yet.</summary>
    public readonly List<Order> Pickups = new List<Order>();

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

    private CounterStation counter;       // drop-off: customers queue, orders are taken
    private CounterStation pickupCounter; // finished clothes wait here, early customers queue here
    private float sinceSpawn = 100f;
    private float firstDelay = 2f;
    private int nextId = 1;
    private ClothType nextType;
    private bool nextStained;
    private readonly List<float> paceSamples = new List<float>();

    private static BalanceConfig B => GameData.Balance;
    private float Elapsed => GameManager.Instance != null ? GameManager.Instance.Elapsed : 0f;

    public void Init(CounterStation counterStation, CounterStation pickup)
    {
        Instance = this;
        counter = counterStation;
        pickupCounter = pickup != null ? pickup : counterStation;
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
            if (o.Queued)
            {
                o.QueueLeft -= dt;
                if (o.QueueLeft <= 0f) LoseCustomer(o);
                continue;
            }
            if (o.Furious) continue;
            o.TimeLeft -= dt;
            if (o.TimeLeft > 0f) continue;
            if (!o.Late)
            {
                // pickup time and the cloth is not ready: the customer comes back and waits at the Pickup counter
                o.Late = true;
                o.TimeLeft = B.pickupWait;
                if (o.Customer == null && pickupCounter != null) Customer.Return(o, pickupCounter, null);
                HUD.NewOrder(o);
                HUD.Toast($"The {o.Type} customer is back - not ready yet! Late = only {Mathf.RoundToInt(B.lateMultiplier * 100)}% pay.", HUD.Warn);
            }
            else
            {
                o.Furious = true;
                o.TimeLeft = 0f;
                HUD.Toast($"The {o.Type} customer is furious! Only {Mathf.RoundToInt(B.furiousMultiplier * 100)}% pay now - or give it back unfinished.", HUD.Bad);
            }
        }

        // paid clothes waiting on the Pickup counter: their customers come for them
        for (int i = Pickups.Count - 1; i >= 0; i--)
        {
            var o = Pickups[i];
            o.TimeLeft -= dt;
            if (o.TimeLeft > 0f) continue;
            Pickups.RemoveAt(i);
            if (o.Cloth != null && o.Cloth.AwaitingPickup && pickupCounter != null) Customer.Return(o, pickupCounter, o.Cloth);
        }
    }

    /// <summary>Take the order of the first customer in line who still holds their cloth (E at the counter).</summary>
    public bool AcceptNext()
    {
        var c = Customer.FirstDropOff();
        if (c == null || counter == null) return false;
        int slot = counter.FreeSlotNear(counter.BellPosition.x);
        if (slot < 0)
        {
            HUD.Toast("The counter is full - make room before taking a new order.", HUD.Warn);
            return false;
        }
        var o = c.Order;
        o.Queued = false;
        o.TimeLeft = o.TotalTime;
        o.SpawnTime = Elapsed;
        o.QueueAtSpawn = Backlog;
        c.HandOver(slot);
        AudioManager.Play(AudioManager.Sfx.Order, 0.6f, 1.5f);
        HUD.NewOrder(o);
        return true;
    }

    /// <summary>Nobody took the order in time: the customer leaves with their cloth (no money, not a failed order).</summary>
    private void LoseCustomer(Order o)
    {
        o.Closed = true;
        ActiveOrders.Remove(o);
        if (GameManager.Instance != null) GameManager.Instance.CustomersLost++;
        if (o.Customer != null) o.Customer.Leave(false);
        else if (o.Cloth != null) Destroy(o.Cloth.gameObject);
        HUD.Toast("A customer waited too long in line and left.", HUD.Warn);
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
        if (c.IsBroken) return o.Estimate.Busy * (c.ReturnBagged ? 0.15f : 0.2f); // bag it, walk to the Pickup counter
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
        if (Customer.LineCount >= B.maxLine) return false;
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
        order.QueueLeft = B.queuePatience;
        cloth.Order = order;
        cloth.OnBroken += HandleBroken;
        cloth.OnDefect += HandleDefect;

        ActiveOrders.Add(order);
        sinceSpawn = 0f;
        ChooseNext();
        UpdateLoad();

        if (placeAt != null)
        {
            // already taken (tests, debug): the cloth is at the station, the customer is away
            placeAt.ForcePlace(cloth);
            AudioManager.Play(AudioManager.Sfx.Order, 0.6f, 1.5f);
            HUD.NewOrder(order);
        }
        else if (counter != null)
        {
            order.Queued = true;
            Customer.Spawn(order, counter);
        }
        return order;
    }

    /// <summary>Money for a delivered order: profit × stars × late × VIP.</summary>
    public static int Payout(Order o, ClothBase cloth, out string detail)
    {
        float mult = B.starPayout[Mathf.Clamp(cloth.Stars, 0, B.starPayout.Length - 1)];
        detail = cloth.Stars < ClothBase.MaxStars ? $" ({cloth.Stars}★)" : "";
        if (o.Furious) { mult *= B.furiousMultiplier; detail += " very late"; }
        else if (o.Late) { mult *= B.lateMultiplier; detail += " late"; }
        if (o.Vip) { mult *= 2f; detail += " VIP x2"; }
        return Mathf.RoundToInt(cloth.Profit * mult);
    }

    /// <summary>Can this finished cloth be delivered now? It needs a free spot on the Pickup counter unless its
    /// customer is right there to take it.</summary>
    public bool CanDeliver(ClothBase cloth)
    {
        var order = cloth != null ? cloth.Order : null;
        if (order == null || !ActiveOrders.Contains(order)) return true; // handled (and thrown away) by Deliver
        if (order.Customer != null) return true;
        return pickupCounter == null || pickupCounter.FreeSlotIndex() >= 0;
    }

    public void Deliver(ClothBase cloth, Vector3 at)
    {
        if (cloth.IsBroken || !cloth.IsFinished || cloth.NeedsRepair) { Return(cloth, at); return; }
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
            // the packed cloth stays on the Pickup counter until its customer picks it up
            if (HandOver(order, cloth)) return;
        }
        else
        {
            HUD.Toast("No customer is waiting for this anymore.", HUD.Warn);
        }
        Destroy(cloth.gameObject);
    }

    /// <summary>What the customer is paid when they collect this cloth in a return bag (ruined: more).</summary>
    public static int ReturnCharge(ClothBase cloth)
        => Mathf.RoundToInt(cloth.Compensate * (cloth.IsBroken ? B.ruinedCompensation : B.returnCompensation));

    /// <summary>Give a cloth back as it is (ruined, or unfinished: bagged at the Pack station): it goes on the Pickup
    /// counter in its return bag, no pay, and the customer is paid ReturnCharge when they collect it.</summary>
    public void Return(ClothBase cloth, Vector3 at)
    {
        var order = cloth.Order;
        if (order == null || !ActiveOrders.Contains(order))
        {
            HUD.Toast("No customer is waiting for this anymore.", HUD.Warn);
            Destroy(cloth.gameObject);
            return;
        }
        int charge = ReturnCharge(cloth);
        bool ruined = cloth.IsBroken;
        order.Closed = true;
        ActiveOrders.Remove(order);
        if (!ruined && GameManager.Instance != null) GameManager.Instance.ClothesReturned++;
        cloth.MarkReturned(charge);
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.5f, 1.5f);
        HUD.Toast(ruined
            ? $"Ruined {cloth.DisplayName} bagged for its customer. They will be paid ${charge} when they collect it."
            : $"{cloth.DisplayName} handed back unfinished. The customer gets a ${charge} refund when they collect it.", HUD.Warn);
        if (HandOver(order, cloth)) return;
        // no room (should not happen: CanDeliver is checked first): settle right away
        if (GameManager.Instance != null) GameManager.Instance.ModifyCash(-charge);
        if (order.Customer != null) order.Customer.Served(null);
        Destroy(cloth.gameObject);
    }

    /// <summary>Put the cloth on the Pickup counter for its customer: served at once when they are waiting,
    /// otherwise "your laundry is ready" and they come soon. False when the counter is full.</summary>
    private bool HandOver(Order order, ClothBase cloth)
    {
        if (pickupCounter == null || !pickupCounter.PlaceForPickup(cloth))
        {
            if (order.Customer != null) order.Customer.Served(null);
            return false;
        }
        cloth.ShowChargeTag();
        if (order.Customer != null) order.Customer.Served(cloth);
        else
        {
            order.TimeLeft = Mathf.Min(order.TimeLeft, B.readyNotice);
            Pickups.Add(order);
        }
        return true;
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

    private void HandleDefect(ClothBase cloth)
    {
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.6f, 1.5f, 0.1f);
        HUD.Toast($"{cloth.DefectReason}  -1★  Fix it at the Repair Bench!", HUD.Warn);
        FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, "-1★ " + ClothBase.DefectName(cloth.CurrentDefect), HUD.Warn);
        Fx.Smoke(cloth.transform.position, 6);
    }

    /// <summary>A cloth is ruined: it still belongs to its customer. It goes back to them at the Pickup counter and
    /// they are paid compensation when they collect it (see Return).</summary>
    private void HandleBroken(ClothBase cloth)
    {
        if (GameManager.Instance != null) GameManager.Instance.ClothesRuined++;
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.8f, 1.5f);
        HUD.Toast(cloth.BrokenReason + $"  Bag it at the Pack station for its customer: they will be paid ${ReturnCharge(cloth)}.", HUD.Bad);
        FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, "RUINED", HUD.Bad);
    }
}
