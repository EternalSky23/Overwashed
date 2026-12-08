using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A customer in the front room.
///  Drop-off: walks in carrying the cloth in both hands and queues in front of the Drop-off counter. The first one
///  in the line rings its bell (and again every few seconds while nobody comes). The player takes the order with E:
///  the cloth goes on the counter and the customer leaves until the pickup time.
///  Pickup: comes back at the pickup time (or soon after the cloth is ready). A ready cloth is taken straight from
///  the Pickup counter; otherwise they queue in front of the Pickup counter, ring its bell and wait a short while
///  before leaving angry. Whoever's cloth is delivered steps out of that line at once (no first-come rule there).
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
    // decoration (the waiting chairs of the front desk)
    private static readonly Vector2[] Chairs =
    {
        new Vector2(-44.9f, -4.0f), new Vector2(-46.2f, -4.0f), new Vector2(-47.5f, -4.0f),
        new Vector2(-35.1f, -4.0f), new Vector2(-33.8f, -4.0f), new Vector2(-32.5f, -4.0f),
    };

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

    private static BalanceConfig B => GameData.Balance;

    /// <summary>A new customer walks in with the cloth and queues at the Drop-off counter.</summary>
    public static Customer Spawn(Order order, CounterStation dropOff)
    {
        var c = Create(order, dropOff);
        c.hands.Carry(order.Cloth.transform, order.Cloth.SetSorting, ClothBase.Size);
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
        go.transform.position = RoomManager.Entrance;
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

    /// <summary>Line spots: a horizontal line in front of the counter, the first one under its bell at the left
    /// end, the rest going right. Everyone faces the front of the line, so the cloth they hold is seen from the side.</summary>
    private Vector2 Spot(int index)
    {
        Vector2 bell = counter != null ? counter.BellPosition : new Vector2(-43f, -0.2f);
        Vector2 front = new Vector2(bell.x + 0.5f, counter != null ? counter.transform.position.y - 2.2f : -2.7f);
        return front + new Vector2(1.3f * index, 0f);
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
        FloatingText.Spawn(transform.position + Vector3.up * 0.9f, "See you later!", HUD.Info, 1.2f);
        LeaveLine();
        happy = true;
        mode = Mode.Leave;
        if (Order.Customer == this) Order.Customer = null;
        Order = null; // the order goes on without them; they come back as a new Customer
    }

    private void Update()
    {
        bool moving = false;
        switch (mode)
        {
            case Mode.InLine:
                int index = LineIndex;
                moving = MoveTo(Spot(index));
                if (!moving)
                {
                    // the first one faces the counter, the others the front of the line (cloth seen from the side)
                    lastMove = index == 0 ? Vector2.up : Vector2.left;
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
                moving = MoveTo(RoomManager.Entrance + Vector2.down * 0.6f);
                if (!moving) Destroy(gameObject);
                break;
        }

        if (anim != null)
        {
            anim.Sitting = false;
            anim.Set(lastMove, moving);
        }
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
        float t = Order.Queued ? Order.QueueLeft / B.queuePatience : Order.TimeLeft / B.pickupWait;
        t = Mathf.Clamp01(t);
        mood.enabled = t < 0.35f;
        patienceBar.SetValue(t, t > 0.5f ? HUD.Good : t > 0.25f ? HUD.Warn : HUD.Bad);
        mood.sprite = PixelArt.Get("mood_angry");
    }

    private bool MoveTo(Vector2 p)
    {
        Vector2 pos = transform.position;
        if (Vector2.Distance(pos, p) < 0.05f) return false;
        Vector2 next = Crowd.Avoid(transform, Vector2.MoveTowards(pos, p, speed * Time.deltaTime), p);
        lastMove = next - pos;
        if (anim == null && Mathf.Abs(lastMove.x) > 0.001f) sr.flipX = lastMove.x < 0f;
        transform.position = next;
        return true;
    }

    public static IEnumerable<Vector2> ChairPositions() => Chairs;

    /// <summary>The clothes are ready: walk to them on the counter, take them, leave.</summary>
    /// <param name="waiting">the packed cloth on the counter (null = no room, they get it handed over)</param>
    public void Served(ClothBase waiting)
    {
        happy = true;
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
            hands.Carry(pickup.transform, pickup.SetSorting, ClothBase.Size);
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
        happy = wasServed;
        LeaveLine();
        mode = Mode.Leave;
        // still carrying the cloth (never dropped it) -> it leaves with them
        if (!wasServed && Order != null && Order.Cloth != null && Order.Cloth.transform.parent == transform)
        {
            hands.Drop();
            Destroy(Order.Cloth.gameObject);
        }
        FloatingText.Spawn(transform.position + Vector3.up * 0.9f, happy ? "Thanks!" : "Too slow!!", happy ? HUD.Good : HUD.Bad, 1.4f);
    }
}
