using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A customer in the front room.
///  Drop-off: walks in carrying the cloth in both hands and queues in front of the Drop-off counter. The first one
///  in the line rings its bell (and again every few seconds while nobody comes). The player takes the order with E:
///  the cloth goes on the counter and the customer leaves until the pickup time.
///  Pickup: comes back at the pickup time (or soon after the cloth is ready). A ready cloth is taken straight from
///  the Pickup counter; otherwise they queue in front of the Pickup counter, ring its bell and wait - getting
///  angrier, but they never leave without their clothes. Whoever's cloth is delivered steps out of that line at
///  once (no first-come rule there). A cloth handed back in a return bag (ruined / unfinished): they are paid its
///  compensation when they take it, and leave unhappy.
/// The bell only ever means one thing: someone at that counter needs you.
/// </summary>
public class Customer : MonoBehaviour
{
    private static readonly string[] Characters = { "Girl", "Businessman", "Grandma", "Grandpa", "Doctor", "Farmer", "Teen", "Waiter", "Builder", "Gardener" };
    private static readonly List<Customer> All = new List<Customer>();
    /// <summary>Customers in line in front of the Drop-off counter; [0] is at the bell.</summary>
    private static readonly List<Customer> DropLine = new List<Customer>();
    /// <summary>Customers back too early, in line in front of the Pickup counter; [0] is at its bell.</summary>
    private static readonly List<Customer> PickLine = new List<Customer>();

    private enum Mode { InLine, Collect, Leave }

    [SerializeField] private float speed = 2.6f;

    public Order Order { get; private set; }
    private Mode mode = Mode.InLine;
    /// <summary>The counter this customer deals with (Drop-off or Pickup).</summary>
    private CounterStation counter;
    private List<Customer> line;
    private SpriteRenderer sr;
    private CharacterAnimator anim;
    private Vector2 lastMove = Vector2.up;
    private WorldBar patienceBar;
    private SpriteRenderer mood;
    private HandCarry hands;
    private bool happy;
    private bool rang;
    private float bellTimer;
    private string packageKey;
    private ClothBase pickup;
    /// <summary>Compensation this customer is paid when collecting (a return bag), 0 = a normal pickup.</summary>
    private int refund;
    private WorldText pileText; // "x3": how many clothes they bring

    private static BalanceConfig B => GameData.Balance;

    /// <summary>A new customer walks in with the cloth and queues at the Drop-off counter.</summary>
    public static Customer Spawn(Order order, CounterStation dropOff)
    {
        var c = Create(order, dropOff);
        c.hands.Carry(order.Cloth.transform, order.Cloth.SetSorting, ClothBase.Size);
        // the other clothes of the order are in the pile too (only the top one is drawn)
        for (int i = 1; i < order.Items.Count; i++)
        {
            var extra = order.Items[i];
            extra.transform.SetParent(c.transform, false);
            extra.transform.localPosition = Vector3.zero;
            extra.SetHidden(true);
        }
        if (order.Items.Count > 1)
            c.pileText = WorldText.Create(c.transform, new Vector2(0.45f, 0.25f), $"x{order.Items.Count}", 0.26f, new Color(1f, 0.95f, 0.6f), 31);
        c.JoinLine(DropLine);
        return c;
    }

    /// <summary>The customer comes back to the Pickup counter: takes the ready cloth (ready != null) or queues
    /// and waits for it.</summary>
    public static Customer Return(Order order, CounterStation pickupCounter, ClothBase ready)
    {
        var c = Create(order, pickupCounter);
        if (ready != null) c.Served(ready);
        else c.JoinLine(PickLine);
        return c;
    }

    private static Customer Create(Order order, CounterStation counterStation)
    {
        var go = new GameObject("Customer");
        go.transform.position = RoomManager.Street; // walks in through the entrance
        var c = go.AddComponent<Customer>();
        c.Order = order;
        c.counter = counterStation;
        order.Customer = c;
        if (string.IsNullOrEmpty(order.Character)) order.Character = Characters[Random.Range(0, Characters.Length)];
        c.Init(order.Character);
        return c;
    }

    private void Init(string character)
    {
        All.Add(this);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("customer");
        sr.color = Color.HSVToRGB(Random.value, 0.35f, 1f);
        sr.sortingOrder = 10;
        Crowd.Register(gameObject);
        anim = CharacterAnimator.TryAttach(sr, character, 24f);
        if (anim != null) sr.color = Color.white;
        hands = HandCarry.Attach(gameObject, anim != null ? anim.SkinColor() : new Color(0.96f, 0.78f, 0.62f), anim);
        Fx.AddShadow(transform, new Vector2(0f, -0.55f), 0.8f, 9);

        patienceBar = WorldBar.Create(transform, new Vector2(0f, 0.72f), 0.8f);
        patienceBar.Show(false);
        mood = new GameObject("Mood").AddComponent<SpriteRenderer>();
        mood.transform.SetParent(transform, false);
        mood.transform.localPosition = new Vector3(0.55f, 0.72f, 0f);
        mood.sortingOrder = 28;
        mood.enabled = false;
    }

    private void OnDestroy()
    {
        All.Remove(this);
        LeaveLine();
        if (Order != null && Order.Customer == this) Order.Customer = null;
    }

    // ---------------- the line ----------------

    /// <summary>People in the drop-off line.</summary>
    public static int LineCount => DropLine.Count;
    /// <summary>People waiting in front of the Pickup counter for clothes that are not ready.</summary>
    public static int PickupLineCount => PickLine.Count;

    /// <summary>First customer in the drop-off line, standing at the counter (null = none).</summary>
    public static Customer FirstDropOff()
    {
        foreach (var c in DropLine) if (c.Order != null && c.Order.Queued && c.AtSpot) return c;
        return null;
    }

    /// <summary>Is the first customer standing at the Drop-off counter right now (not still walking up)?</summary>
    public static bool SomeoneAtCounter => DropLine.Count > 0 && DropLine[0].AtSpot;

    private int LineIndex => line != null ? line.IndexOf(this) : -1;
    /// <summary>Standing (or walking up) in a line.</summary>
    public bool InLine => mode == Mode.InLine;
    private bool AtSpot => mode == Mode.InLine && Vector2.Distance(transform.position, Spot(LineIndex)) < 0.1f;

    private void JoinLine(List<Customer> l)
    {
        mode = Mode.InLine;
        line = l;
        if (!l.Contains(this)) l.Add(this);
    }

    private void LeaveLine()
    {
        if (line != null) line.Remove(this);
        line = null;
    }

    // the snake line: rows per column, distance between people in a column and between columns
    private const int LineRows = 3;
    private const float LineStepY = 0.95f, LineStepX = 1.05f;

    /// <summary>
    /// Line spots: a snake, like a queue between ropes. The first one stands in front of the middle of the counter;
    /// the line goes down that column, up the next one, down the next... each column a step nearer the entrance,
    /// so newcomers join at the end next to the door.
    /// </summary>
    private Vector2 Spot(int index)
    {
        Vector2 c = counter != null ? (Vector2)counter.transform.position : RoomManager.Front(-3.6f, -0.5f);
        float toDoor = Mathf.Sign(RoomManager.Entrance.x - c.x);
        float top = c.y - 2.1f;
        // walk the snake, leaving out spots in front of the entrance door (the way in stays clear)
        for (int k = 0, found = 0; ; k++)
        {
            int col = k / LineRows, row = k % LineRows;
            if (col % 2 == 1) row = LineRows - 1 - row; // odd columns are walked upwards
            var p = new Vector2(c.x + toDoor * LineStepX * col, top - LineStepY * row);
            bool byDoor = Mathf.Abs(p.x - RoomManager.Entrance.x) < 2.1f && p.y < top - LineStepY * 1.5f;
            if (byDoor && k < 60) continue;
            if (found++ == index) return p;
        }
    }

    /// <summary>The order was taken: the cloth goes on the counter and the customer leaves until pickup.</summary>
    public void HandOver(int slot)
    {
        if (Order.Cloth != null && Order.Cloth.transform.parent == transform)
        {
            hands.Drop();
            Order.Cloth.transform.localScale = Vector3.one * ClothBase.Size;
            counter.PlaceAt(slot, Order.Cloth);
        }
        // the rest of the pile: next to it
        for (int i = 1; i < Order.Items.Count; i++)
        {
            var extra = Order.Items[i];
            if (extra == null || extra.transform.parent != transform) continue;
            extra.transform.localScale = Vector3.one * ClothBase.Size;
            counter.PlaceAt(counter.FreeSlotNear(counter.SlotPosition(slot).x), extra);
        }
        if (pileText != null) Destroy(pileText.gameObject);
        FloatingText.Spawn(transform.position + Vector3.up * 0.9f, "See you later!", HUD.Info, 1.2f);
        LeaveLine();
        happy = true;
        mode = Mode.Leave;
        if (Order.Customer == this) Order.Customer = null;
        Order = null; // the order goes on without them; they come back as a new Customer
    }

    private void Update()
    {
        if (FocusTime.Active) return; // frozen mid-step
        bool moving = false;
        switch (mode)
        {
            case Mode.InLine:
                int index = LineIndex;
                moving = MoveTo(Spot(index));
                if (!moving)
                {
                    // the first one faces the counter, the others the one ahead of them in the snake
                    lastMove = index == 0 ? Vector2.up : (Spot(index - 1) - Spot(index)).normalized;
                    if (index == 0) Bell();
                }
                break;
            case Mode.Collect:
                float px = pickup != null ? pickup.transform.position.x : counter.transform.position.x;
                moving = MoveTo(new Vector2(px, counter.transform.position.y - 1.45f));
                if (!moving)
                {
                    TakePackage();
                    Leave(true);
                }
                break;
            case Mode.Leave:
                moving = MoveTo(RoomManager.Street); // out through the entrance
                if (!moving) Destroy(gameObject);
                break;
        }

        if (anim != null) anim.Set(lastMove, moving);
        hands.Tick(lastMove, moving);
        UpdatePatience();
    }

    /// <summary>First in line: ring once on arrival, then again every few seconds while still waiting.</summary>
    private void Bell()
    {
        bellTimer -= Time.deltaTime;
        if (rang && bellTimer > 0f) return;
        bool first = !rang;
        rang = true;
        bellTimer = B.bellRepeat;
        if (counter != null) counter.RingBell();
        if (first && RoomManager.Instance != null && RoomManager.Instance.Current != Room.Front)
            HUD.Toast(line == DropLine ? "DING! A customer wants to drop off laundry." : "DING! A customer is at the Pickup counter, waiting for their clothes.", HUD.Info);
    }

    private void UpdatePatience()
    {
        bool show = Order != null && mode == Mode.InLine && !Order.Closed;
        patienceBar.Show(show);
        if (!show) { mood.enabled = false; return; }
        float t = Order.Queued ? Order.QueueLeft / B.queuePatience : Order.Furious ? 0f : Order.TimeLeft / B.pickupWait;
        t = Mathf.Clamp01(t);
        mood.enabled = t < 0.35f;
        patienceBar.SetValue(t, t > 0.5f ? HUD.Good : t > 0.25f ? HUD.Warn : HUD.Bad);
        mood.sprite = PixelArt.Get("mood_angry");
    }

    private bool MoveTo(Vector2 p)
    {
        Vector2 pos = transform.position;
        if (Vector2.Distance(pos, p) < 0.05f) return false;
        Vector2 via = RoomManager.ViaEntrance(pos, p, out bool lane); // in and out through the door, not the wall
        Vector2 next = Vector2.MoveTowards(pos, via, speed * Time.deltaTime);
        if (!lane) next = Crowd.Avoid(transform, next, p);
        lastMove = next - pos;
        if (anim == null && Mathf.Abs(lastMove.x) > 0.001f) sr.flipX = lastMove.x < 0f;
        transform.position = next;
        return true;
    }


    /// <summary>The clothes are ready: walk to them on the counter, take them, leave.</summary>
    /// <param name="waiting">the packed cloth on the counter (null = no room, they get it handed over)</param>
    public void Served(ClothBase waiting)
    {
        refund = waiting != null ? waiting.ReturnCharge : 0;
        happy = refund == 0;
        LeaveLine();
        mode = Mode.Collect;
        pickup = waiting;
        if (Order != null) packageKey = PixelArt.ClothKey(Order.Type) + "_folded";
    }

    /// <summary>Pick up the packed cloth at the counter and carry it out with both hands.</summary>
    private void TakePackage()
    {
        if (hands.IsCarrying) return;
        if (pickup != null && counter.NpcTake(pickup) != null)
        {
            pickup.AwaitingPickup = false;
            pickup.ClearChargeTag();
            hands.Carry(pickup.transform, pickup.SetSorting, ClothBase.Size);
            if (refund > 0)
            {
                if (GameManager.Instance != null) GameManager.Instance.ModifyCash(-refund);
                FloatingText.Spawn(transform.position + Vector3.up * 1.2f, $"-${refund}", HUD.Bad, 1.4f);
                AudioManager.Play(AudioManager.Sfx.Ruined, 0.5f, 1.2f);
            }
            return;
        }
        if (string.IsNullOrEmpty(packageKey)) return;
        var pkg = new GameObject("Package").AddComponent<SpriteRenderer>();
        pkg.sprite = PixelArt.Get(packageKey);
        hands.Carry(pkg.transform, o => pkg.sortingOrder = o, ClothBase.Size);
    }

    /// <summary>Leave the shop (angry when not served).</summary>
    public void Leave(bool wasServed)
    {
        if (mode == Mode.Leave) return;
        happy = wasServed && refund == 0;
        LeaveLine();
        mode = Mode.Leave;
        // still carrying the cloth (never dropped it) -> it leaves with them
        if (!wasServed && Order != null && Order.Cloth != null && Order.Cloth.transform.parent == transform)
        {
            hands.Drop();
            foreach (var c in Order.Items) if (c != null && c.transform.parent == transform) Destroy(c.gameObject);
            Destroy(Order.Cloth.gameObject);
        }
        string say = happy ? "Thanks!" : refund > 0 ? "Never again..." : "Too slow!!";
        FloatingText.Spawn(transform.position + Vector3.up * 0.9f, say, happy ? HUD.Good : HUD.Bad, 1.4f);
    }
}
