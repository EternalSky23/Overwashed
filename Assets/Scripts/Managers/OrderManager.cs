using System.Collections.Generic;
using UnityEngine;

/// <summary>One customer order: 1 to 3 clothes, processed one by one and handed back together in one bag.</summary>
public class Order
{
    public int Id;
    /// <summary>The first (or only) cloth of the order.</summary>
    public ClothBase Cloth;
    /// <summary>All the clothes of the order (Items[0] == Cloth).</summary>
    public readonly List<ClothBase> Items = new List<ClothBase>();
    /// <summary>Pacing estimate and starting stain of each item (parallel to Items).</summary>
    public readonly List<PacingModel.Estimate> ItemEstimates = new List<PacingModel.Estimate>();
    public readonly List<bool> ItemStained = new List<bool>();
    /// <summary>The bag put on the Pickup counter for this order (its customer collects it).</summary>
    public ClothBase HandedOver;
    public bool Multi => Items.Count > 1;

    private static readonly Color[] TagColors =
    {
        new Color(0.25f, 0.5f, 0.95f), new Color(0.9f, 0.35f, 0.6f), new Color(0.2f, 0.65f, 0.45f),
        new Color(0.85f, 0.45f, 0.1f), new Color(0.55f, 0.35f, 0.85f), new Color(0.1f, 0.6f, 0.7f),
    };
    /// <summary>Colour of the order's tag on its clothes and on its card.</summary>
    public Color TagColor => TagColors[Id % TagColors.Length];
    public string TagHex => "#" + ColorUtility.ToHtmlStringRGB(TagColor);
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
    private int nextCount = 1;
    // the day plan being played back, the next planned customer, and what SpawnOrder should give them
    private DayPlan plan;
    private int planIndex;
    private DayPlan.Visit planned;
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
        plan = DayPlan.Start(); // today's customers and events, worked out now (null: endless / free play)
        planIndex = 0;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning) return;
        if (FocusTime.Active) return; // time stands still: no new customers, every order timer waits
        float dt = Time.deltaTime;

        UpdatePhase();
        UpdateLoad();

        sinceSpawn += dt;
        firstDelay -= dt;
        if (plan != null) { if (AutoSpawn) SpawnFromPlan(); }
        else if (AutoSpawn && firstDelay <= 0f && ShouldSpawn()) SpawnOrder(nextType, nextStained);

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
                BreakStreak("a customer is back and it's not ready");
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
            var bag = o.HandedOver != null ? o.HandedOver : o.Cloth;
            if (bag != null && bag.AwaitingPickup && pickupCounter != null) Customer.Return(o, pickupCounter, bag);
        }
    }

    /// <summary>Take the order of the first customer in line who still holds their cloth (E at the counter).</summary>
    public bool AcceptNext()
    {
        var c = Customer.FirstDropOff();
        if (c == null || counter == null) return false;
        int slot = counter.FreeSlotNear(counter.BellPosition.x);
        var o = c.Order;
        if (slot < 0 || counter.FreeSlotCount() < o.Items.Count)
        {
            HUD.Toast(o.Items.Count > 1 ? $"This customer brings {o.Items.Count} clothes - make room for them on the counter first."
                                        : "The counter is full - make room before taking a new order.", HUD.Warn);
            return false;
        }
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
        else foreach (var c in o.Items) if (c != null) Destroy(c.gameObject);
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
        Load = Backlog / Mathf.Max(1f, B.capacityWindow * Pace * GameData.CustomerScale);
    }

    /// <summary>Remaining player work of an order (busy time × share of steps left, + repairs).</summary>
    public static float RemainingBusy(Order o)
    {
        if (o.Cloth == null) return 0f;
        if (!o.Multi) return ItemBusy(o.Cloth, o.Estimate, o.Stained);
        float sum = 0f;
        for (int i = 0; i < o.Items.Count; i++)
        {
            var c = o.Items[i];
            if (c == null) continue;
            if (c.BagCarrier != null) continue; // packed into the order's bag
            sum += ItemBusy(c, o.ItemEstimates[i], o.ItemStained[i]);
        }
        return sum;
    }

    private static float ItemBusy(ClothBase c, PacingModel.Estimate e, bool stainedAtStart)
    {
        if (c.IsBroken) return e.Busy * (c.ReturnBagged ? 0.15f : 0.2f); // bag it, walk to the Pickup counter
        int total = c.GetProcedure().Length + (stainedAtStart ? 1 : 0);
        int done = c.StepIndex + (stainedAtStart && !c.IsStained ? 1 : 0);
        float left = c.IsFinished ? 0.15f : 1f - (float)done / Mathf.Max(1, total);
        float busy = e.Busy * left;
        if (c.NeedsRepair) busy += B.repairTime + 6f; // walk to the bench and back
        return busy;
    }

    /// <summary>The day plan: each customer comes in at their time, whatever the players are doing. Only a full
    /// counter or a full line holds them back (they come as soon as there is room).</summary>
    private void SpawnFromPlan()
    {
        while (planIndex < plan.Visits.Count && plan.Visits[planIndex].At <= Elapsed)
        {
            var v = plan.Visits[planIndex];
            if (counter == null || Customer.LineCount >= B.maxLine) return;
            int pendingDropOffs = 0;
            foreach (var o in ActiveOrders) if (o.Cloth != null && o.Customer != null && o.Cloth.transform.parent == o.Customer.transform) pendingDropOffs += o.Items.Count;
            if (counter.FreeSlotCount() - pendingDropOffs < v.Types.Count) return;
            planned = v;
            try
            {
                var o = SpawnOrder(v.Types[0], v.Stained[0], null, v.Vip, v.Types.Count);
                if (o != null && v.Vip) HUD.Toast("A VIP customer! Double pay - but they are impatient.", HUD.Info);
            }
            finally { planned = null; }
            planIndex++;
        }
    }

    private bool ShouldSpawn()
    {
        if (sinceSpawn < B.minSpawnGap / GameData.CustomerScale) return false;
        if (ActiveOrders.Count >= Mathf.RoundToInt(B.maxActiveOrders * GameData.CustomerScale)) return false;
        if (counter == null) return false;
        if (Customer.LineCount >= B.maxLine) return false;
        // 2 or 3 clothes may have opened since the last pick: the first such customer must bring them
        int open = OpenCount();
        if ((open >= 3 && !seenThree && nextCount != 3) || (open >= 2 && !seenTwo && nextCount == 1)) nextCount = PickCount();
        int pendingDropOffs = 0;
        foreach (var o in ActiveOrders) if (o.Cloth != null && o.Customer != null && o.Cloth.transform.parent == o.Customer.transform) pendingDropOffs += o.Items.Count;
        if (counter.FreeSlotCount() - pendingDropOffs < nextCount) return false;
        if (ActiveOrders.Count == 0) return true; // never leave the player idle
        var est = PacingModel.For(nextType, nextStained);
        est.Active *= nextCount; est.Handle *= nextCount; est.Walk *= nextCount; // roughly: more clothes, more work
        float capacity = PacingModel.TargetLoad(Elapsed) * B.capacityWindow * Pace * GameData.CustomerScale; // two players: 2x
        return Backlog + est.Busy * 0.5f <= capacity;
    }

    private void ChooseNext()
    {
        nextType = PickType();
        nextStained = Random.value < GameData.Cloth(nextType).stainChance;
        nextCount = PickCount();
    }

    /// <summary>How many clothes the next customer brings: 1, later sometimes 2 or 3. On a day that has them, the
    /// first customer after 2 (3) clothes open always brings 2 (3), so every such day shows one; after that it is
    /// random, but never two orders of several in a row, and at most 2 of them going on (the Bag Hooks has 3 hooks).</summary>
    private int PickCount()
    {
        int open = OpenCount();
        if (open <= 1) return 1;
        if (open >= 3 && !seenThree) return 3;
        if (!seenTwo) return 2;
        if (lastWasMulti || ActiveMulti() >= 2) return 1;
        float r = Random.value;
        if (open >= 3 && r < B.threeClothChance) return 3;
        // (the 2-cloth chance on its own: before 3 opened it used to add the 3-cloth chance too, 55% instead of 35%)
        if (r < (open >= 3 ? B.threeClothChance : 0f) + B.twoClothChance) return 2;
        return 1;
    }

    /// <summary>The most clothes a customer may bring right now (1 - 3).</summary>
    private int OpenCount()
    {
        var day = GameData.Day;
        float two = day != null ? day.twoClothFrom : B.twoClothAfter;
        float three = day != null ? day.threeClothFrom : B.threeClothAfter;
        if (three >= 0f && Elapsed >= three) return 3;
        if (two >= 0f && Elapsed >= two) return 2;
        return 1;
    }

    private int ActiveMulti()
    {
        int n = 0;
        foreach (var o in ActiveOrders) if (o.Multi) n++;
        return n;
    }

    // the guaranteed first order of 2 / 3 clothes today, and whether the last order had several
    private bool seenTwo, seenThree, lastWasMulti;

    /// <summary>Extra pay for an order of n clothes that all come back done.</summary>
    public static float MultiBonus(int n) => n >= 3 ? B.threeClothBonus : n == 2 ? B.twoClothBonus : 0f;

    /// <summary>What the whole order pays when every cloth is done (the card shows this).</summary>
    public static int OrderPayout(Order o)
    {
        if (!o.Multi) return o.Cloth != null ? Payout(o, o.Cloth, out _) : 0;
        int sum = 0;
        foreach (var c in o.Items) if (c != null) sum += Payout(o, c, out _);
        return Mathf.RoundToInt(sum * (1f + MultiBonus(o.Items.Count)));
    }

    /// <summary>This cloth type comes now (today's settings; in free play its own unlock time).</summary>
    public bool IsUnlocked(ClothType t)
    {
        var day = GameData.Day;
        if (day == null) return GameData.Cloth(t).unlockAfter <= Elapsed;
        float from = day.From(t);
        return from >= 0f && from <= Elapsed;
    }

    private ClothType PickType()
    {
        float total = 0f;
        var pool = new List<ClothData>();
        foreach (var t in GameData.AllTypes())
        {
            var d = GameData.Cloth(t);
            if (IsUnlocked(t)) { pool.Add(d); total += d.weight; }
        }
        float r = Random.value * total;
        var type = pool.Count > 0 ? pool[0].type : ClothType.TShirt;
        foreach (var d in pool)
        {
            r -= d.weight;
            if (r <= 0f) { type = d.type; break; }
        }
        return type;
    }

    /// <summary>A new order. count = how many clothes (0 = the director's choice for an automatic order, 1 for a
    /// forced type); extra clothes are random unlocked types.</summary>
    public Order SpawnOrder(ClothType? forcedType = null, bool? forcedStain = null, Station placeAt = null, bool vip = false, int count = 0)
    {
        var type = forcedType ?? nextType;
        if (count <= 0) count = forcedType == null ? nextCount : 1;
        bool stained = forcedStain ?? (forcedType == null ? nextStained : Random.value < GameData.Cloth(type).stainChance);

        var order = new Order { Id = nextId++, Type = type, Vip = vip };
        var est = new PacingModel.Estimate();
        var types = new List<ClothType>();
        for (int i = 0; i < count; i++)
        {
            var t = planned != null && i < planned.Types.Count ? planned.Types[i] : i == 0 ? type : PickType();
            bool st = planned != null && i < planned.Stained.Count ? planned.Stained[i] : i == 0 ? stained : Random.value < GameData.Cloth(t).stainChance;
            var cloth = CreateCloth(t);
            cloth.SetColor(Random.Range(0, PixelArt.ClothColors)); // each cloth in one of its 4 colours
            cloth.SetStained(st);
            st = cloth.IsStained;
            var e = PacingModel.For(t, st);
            order.Items.Add(cloth);
            order.ItemEstimates.Add(e);
            order.ItemStained.Add(st);
            types.Add(t);
            // the player works on one cloth at a time, the machines run side by side (queueing when there are
            // more clothes than machines of a kind)
            est.Walk += e.Walk; est.Handle += e.Handle; est.Active += e.Active;
        }
        est.Passive = PacingModel.SharedPassive(types, order.ItemStained);
        order.Cloth = order.Items[0];
        order.Stained = order.ItemStained[0];
        order.Estimate = est;
        order.TotalTime = PacingModel.Patience(est, vip, PatienceBonus, count);
        if (planned != null) order.TotalTime = planned.Patience * (1f + PatienceBonus); // the plan: how long the ideal players took, with slack
        order.SpawnTime = Elapsed;
        order.QueueAtSpawn = Backlog;
        order.TimeLeft = order.TotalTime;
        order.QueueLeft = B.queuePatience;
        foreach (var c in order.Items)
        {
            c.Order = order;
            c.OnBroken += HandleBroken;
            c.OnDefect += HandleDefect;
            c.RefreshTag();
        }

        ActiveOrders.Add(order);
        sinceSpawn = 0f;
        if (count == 2) seenTwo = true;
        if (count == 3) seenThree = true;
        if (forcedType == null) lastWasMulti = count > 1;
        ChooseNext();
        UpdateLoad();

        if (placeAt != null)
        {
            // already taken (tests, debug): the clothes are at the station (or the counter), the customer is away
            foreach (var c in order.Items)
                if (!placeAt.ForcePlace(c) && (counter == null || !counter.ForcePlace(c))) Destroy(c.gameObject);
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

    private static ClothBase CreateCloth(ClothType type)
    {
        var go = new GameObject("Cloth_" + type);
        switch (type)
        {
            case ClothType.Shirt: return go.AddComponent<Shirt>();
            case ClothType.Sweater: return go.AddComponent<Sweater>();
            case ClothType.Suit: return go.AddComponent<Suit>();
            default: return go.AddComponent<TShirt>();
        }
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

    // ---------------- On-time streak ----------------

    /// <summary>On-time deliveries in a row (the customer had not come back yet).</summary>
    public int Streak { get; private set; }
    /// <summary>Tip on top of the next on-time delivery's pay if the streak goes on (0.3 = +30%).</summary>
    public static float TipRate(int streak) => Mathf.Min(streak, B.tipStreakMax) * B.tipPerStreak;
    /// <summary>The streak was lost (the count it had), for the HUD.</summary>
    public event System.Action<int> OnStreakBroken;

    /// <summary>Tests / screenshots.</summary>
    public void DebugSetStreak(int n) => Streak = n;
    public void DebugBreakStreak() => BreakStreak("test");

    private void BreakStreak(string why)
    {
        if (Streak <= 0) return;
        int had = Streak;
        Streak = 0;
        OnStreakBroken?.Invoke(had);
        if (had >= 2) HUD.Toast($"Streak of {had} lost ({why}) - tips start again from +{Mathf.RoundToInt(TipRate(1) * 100)}%.", HUD.Warn);
    }

    public void Deliver(ClothBase cloth, Vector3 at)
    {
        if (cloth.MultiOrder) { DeliverBag(cloth, at); return; }
        if (cloth.IsBroken || !cloth.IsFinished || cloth.NeedsRepair) { Return(cloth, at); return; }
        var order = cloth.Order;
        if (order != null && ActiveOrders.Contains(order))
        {
            int cash = Payout(order, cloth, out string detail);
            int score = Mathf.RoundToInt(cloth.ScoreGain * (cash / (float)Mathf.Max(1, cloth.Profit)));
            cloth.Deliver(cash, score);
            var gm = GameManager.Instance;
            if (order.Late && gm != null) gm.LateDeliveries++;
            // on time (the customer has not come back yet): the streak goes on and they tip
            int tip = 0;
            if (order.Late || order.Furious) BreakStreak("late");
            else
            {
                Streak++;
                tip = Mathf.RoundToInt(cash * TipRate(Streak));
                if (gm != null)
                {
                    gm.AddTip(tip);
                    gm.BestStreak = Mathf.Max(gm.BestStreak, Streak);
                }
            }
            AudioManager.Play(AudioManager.Sfx.Deliver, 0.9f, 2f);
            order.Closed = true;
            ActiveOrders.Remove(order);
            string tipText = tip > 0 ? $" +${tip} tip (x{Streak} on time)" : "";
            HUD.Toast($"{cloth.DisplayName} delivered! +${cash}{detail}{tipText}", HUD.Good);
            FloatingText.Spawn(at + Vector3.up * 0.5f, $"+${cash}", HUD.Good);
            if (tip > 0) FloatingText.Spawn(at + Vector3.up * 1.0f, $"+${tip} tip  x{Streak}", new Color(1f, 0.8f, 0.25f), 1.5f);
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

    /// <summary>The bag of an order of several clothes (all of them in it, from the Bag Hooks): the done ones are
    /// paid now (+ the bonus when every one is done, + the streak tip when on time and nothing goes back); for the
    /// ruined / unfinished ones the customer is paid compensation when they collect the bag.</summary>
    private void DeliverBag(ClothBase bag, Vector3 at)
    {
        var order = bag.Order;
        var gm = GameManager.Instance;
        if (order == null || !ActiveOrders.Contains(order))
        {
            HUD.Toast("No customer is waiting for this anymore.", HUD.Warn);
            Destroy(bag.gameObject);
            return;
        }
        int pay = 0, score = 0, charge = 0, good = 0, returned = 0, ruined = 0;
        foreach (var c in bag.Bundle)
        {
            bool done = c.IsFinished && !c.NeedsRepair && !c.IsBroken && !c.ReturnBagged;
            if (done)
            {
                int p = Payout(order, c, out _);
                pay += p;
                score += Mathf.RoundToInt(c.ScoreGain * (p / (float)Mathf.Max(1, c.Profit)));
                good++;
            }
            else
            {
                charge += ReturnCharge(c);
                if (c.IsBroken) ruined++; else returned++;
            }
        }
        bool allDone = good == order.Items.Count;
        int bonus = allDone ? Mathf.RoundToInt(pay * MultiBonus(order.Items.Count)) : 0;
        pay += bonus;
        int tip = 0;
        if (order.Late || order.Furious) BreakStreak("late");
        else if (!allDone) BreakStreak("handed back");
        else
        {
            Streak++;
            tip = Mathf.RoundToInt(pay * TipRate(Streak));
        }
        if (gm != null)
        {
            gm.AddPay(pay);
            gm.AddTip(tip);
            gm.ModifyScore(score);
            gm.ClothesDelivered += good;
            gm.ClothesReturned += returned;
            if (order.Late) gm.LateDeliveries++;
            if (tip > 0) gm.BestStreak = Mathf.Max(gm.BestStreak, Streak);
        }
        order.Closed = true;
        ActiveOrders.Remove(order);
        if (charge > 0) bag.MarkReturned(charge); // the customer is paid this when they collect the bag
        AudioManager.Play(charge > 0 ? AudioManager.Sfx.Ruined : AudioManager.Sfx.Deliver, 0.9f, 2f);
        string extra = (bonus > 0 ? $" (+${bonus} for all {order.Items.Count})" : "") + (tip > 0 ? $" +${tip} tip (x{Streak} on time)" : "");
        string back = charge > 0 ? $"  {returned + ruined} going back: the customer gets ${charge} when they collect it." : "";
        HUD.Toast($"Order #{order.Id} delivered: {good} of {order.Items.Count} done, +${pay}{extra}.{back}", charge > 0 ? HUD.Warn : HUD.Good);
        if (pay > 0) FloatingText.Spawn(at + Vector3.up * 0.5f, $"+${pay}", HUD.Good);
        if (tip > 0) FloatingText.Spawn(at + Vector3.up * 1.0f, $"+${tip} tip  x{Streak}", new Color(1f, 0.8f, 0.25f), 1.5f);
        Fx.Burst(at + Vector3.up * 0.3f, new Color(1f, 0.85f, 0.3f), 14, 3f);
        RecordPace(order);
        if (HandOver(order, bag)) return;
        if (gm != null) gm.PayRefund(charge);
        Destroy(bag.gameObject);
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
        BreakStreak(ruined ? "ruined" : "handed back");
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
        if (GameManager.Instance != null) GameManager.Instance.PayRefund(charge);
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
        order.HandedOver = cloth;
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
        HUD.Toast($"{cloth.DefectReason}  -1★  Fix it at the Fix Bench!", HUD.Warn);
        FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, "-1★ " + ClothBase.DefectName(cloth.LastDefect), HUD.Warn);
        Fx.Smoke(cloth.transform.position, 6);
    }

    /// <summary>A cloth is ruined: it still belongs to its customer. It goes back to them at the Pickup counter and
    /// they are paid compensation when they collect it (see Return).</summary>
    private void HandleBroken(ClothBase cloth)
    {
        if (GameManager.Instance != null) GameManager.Instance.ClothesRuined++;
        BreakStreak("a cloth was ruined");
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.8f, 1.5f);
        HUD.Toast(cloth.BrokenReason + $"  Bag it at the Pack station for its customer: they will be paid ${ReturnCharge(cloth)}.", HUD.Bad);
        FloatingText.Spawn(cloth.transform.position + Vector3.up * 0.5f, "RUINED", HUD.Bad);
    }
}
