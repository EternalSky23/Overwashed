using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A customer in the front room: walks in carrying the cloth in both hands, drops it on the counter, sits down
/// on a chair with a patience bar, and leaves with the packed cloth in hand (paid) or angry (order cancelled).
/// </summary>
public class Customer : MonoBehaviour
{
    private static readonly string[] Characters = { "Girl", "Businessman", "Grandma", "Grandpa", "Doctor", "Farmer", "Teen", "Waiter", "Builder", "Gardener" };
    private static readonly List<Customer> All = new List<Customer>();
    private static readonly Vector2[] Chairs =
    {
        new Vector2(-44.9f, -3.3f), new Vector2(-46.2f, -3.3f), new Vector2(-47.5f, -3.3f),
        new Vector2(-35.1f, -3.3f), new Vector2(-33.8f, -3.3f), new Vector2(-32.5f, -3.3f),
    };

    private enum Mode { WalkIn, AtCounter, ToChair, Waiting, Collect, Leave }

    [SerializeField] private float speed = 2.6f;

    public Order Order { get; private set; }
    private Mode mode = Mode.WalkIn;
    private CounterStation counter;
    private int counterIndex = -1;
    private int chair = -1;
    private Vector2 target;
    private SpriteRenderer sr;
    private CharacterAnimator anim;
    private Vector2 lastMove = Vector2.up;
    private WorldBar patienceBar;
    private SpriteRenderer mood;
    private HandCarry hands;
    private bool happy;

    /// <param name="carry">false = the cloth is already on the counter, walk straight to a chair.</param>
    public static Customer Spawn(Order order, CounterStation counterStation, bool carry)
    {
        var go = new GameObject("Customer");
        go.transform.position = RoomManager.Entrance;
        var c = go.AddComponent<Customer>();
        c.Order = order;
        c.counter = counterStation;
        order.Customer = c;

        if (carry)
        {
            order.Cloth.transform.localScale = Vector3.one * 0.6f;
            c.hands.Carry(order.Cloth.transform, order.Cloth.SetSorting);
            c.ChooseCounterSpot();
        }
        else
        {
            c.chair = c.FreeChair();
            c.mode = Mode.ToChair;
            go.transform.position = c.ChairPos() + Vector2.down * 0.3f;
        }
        return c;
    }

    private void Awake()
    {
        All.Add(this);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("customer");
        sr.color = Color.HSVToRGB(Random.value, 0.35f, 1f);
        sr.sortingOrder = 10;
        string ch = Characters[Random.Range(0, Characters.Length)];
        anim = CharacterAnimator.TryAttach(sr, ch, 24f);
        if (anim != null) sr.color = Color.white;
        hands = HandCarry.Attach(gameObject, anim != null ? anim.SkinColor() : new Color(0.96f, 0.78f, 0.62f));
        Fx.AddShadow(transform, new Vector2(0f, -0.55f), 0.8f, 9);

        patienceBar = WorldBar.Create(transform, new Vector2(0f, 0.85f), 0.8f);
        patienceBar.Show(false);
        mood = new GameObject("Mood").AddComponent<SpriteRenderer>();
        mood.transform.SetParent(transform, false);
        mood.transform.localPosition = new Vector3(0.55f, 0.85f, 0f);
        mood.sortingOrder = 28;
        mood.enabled = false;
    }

    private void OnDestroy() => All.Remove(this);

    private void ChooseCounterSpot()
    {
        counterIndex = counter != null ? counter.FreeSlotIndex() : -1;
        target = counterIndex >= 0 ? counter.SlotPosition(counterIndex) + new Vector2(0f, -1.2f) : new Vector2(-40f, -2.3f);
    }

    private void Update()
    {
        bool moving = false;
        switch (mode)
        {
            case Mode.WalkIn:
                moving = MoveTo(target);
                if (!moving)
                {
                    if (counterIndex < 0 || !counter.HasFreeSlot()) { ChooseCounterSpot(); if (counterIndex < 0) break; }
                    mode = Mode.AtCounter;
                }
                break;
            case Mode.AtCounter:
                if (Order.Cloth != null && Order.Cloth.transform.parent == transform)
                {
                    if (counter.FreeSlotIndex() < 0) break; // wait for room on the counter
                    hands.Drop();
                    Order.Cloth.transform.localScale = Vector3.one * 0.85f;
                    counter.PlaceAt(counterIndex, Order.Cloth);
                    AudioManager.Play(AudioManager.Sfx.Order, 0.6f, 1.5f);
                    FloatingText.Spawn(transform.position + Vector3.up * 0.9f, "Please!", HUD.Info, 1f);
                }
                chair = FreeChair();
                mode = Mode.ToChair;
                break;
            case Mode.ToChair:
                moving = MoveTo(ChairPos());
                if (!moving) { mode = Mode.Waiting; lastMove = Vector2.down; }
                break;
            case Mode.Waiting:
                break;
            case Mode.Collect:
                float px = pickup != null ? pickup.transform.position.x : counter.transform.position.x;
                moving = MoveTo(new Vector2(px, counter.transform.position.y - 1.2f));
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
            anim.Sitting = mode == Mode.Waiting;
            anim.Set(lastMove, moving);
        }
        hands.Tick(lastMove, moving);
        UpdatePatience();
    }

    private void UpdatePatience()
    {
        bool show = Order != null && mode != Mode.Leave && mode != Mode.Collect && !Order.Closed;
        patienceBar.Show(show);
        mood.enabled = show && (Order.Late || Order.TimeLeft / Order.TotalTime < 0.35f);
        if (!show) return;
        float t = Mathf.Clamp01(Order.TimeLeft / Order.TotalTime);
        if (Order.Late) t = Mathf.Clamp01(Order.TimeLeft / (Order.TotalTime * GameData.Balance.lateGraceFraction));
        patienceBar.SetValue(t, Order.Late ? HUD.Bad : t > 0.5f ? HUD.Good : HUD.Warn);
        mood.sprite = PixelArt.Get(Order.Late ? "mood_angry" : "mood_ok");
    }

    private bool MoveTo(Vector2 p)
    {
        Vector2 pos = transform.position;
        if (Vector2.Distance(pos, p) < 0.05f) return false;
        Vector2 next = Vector2.MoveTowards(pos, p, speed * Time.deltaTime);
        lastMove = next - pos;
        if (anim == null && Mathf.Abs(lastMove.x) > 0.001f) sr.flipX = lastMove.x < 0f;
        transform.position = next;
        return true;
    }

    /// <summary>Where the customer's sprite goes to sit: lap on the seat edge, shins hanging in front of the chair.</summary>
    private Vector2 ChairPos() => chair >= 0 ? Chairs[chair] + new Vector2(0f, SeatOffset) : new Vector2(-41f, -4.3f);
    public const float SeatOffset = 0.31f; // lap row of the seated pose lines up with the seat's front edge

    private int FreeChair()
    {
        for (int i = 0; i < Chairs.Length; i++)
        {
            bool used = false;
            foreach (var c in All) if (c != this && c.chair == i && c.mode != Mode.Leave) used = true;
            if (!used) return i;
        }
        return -1;
    }

    public static IEnumerable<Vector2> ChairPositions() => Chairs;

    /// <summary>The order was delivered: come to the counter, pay, leave.</summary>
    /// <param name="waiting">the packed cloth on the counter (null = no room, they get it handed over)</param>
    public void Served(ClothBase waiting)
    {
        happy = true;
        chair = -1;
        mode = Mode.Collect;
        pickup = waiting;
        if (Order != null) packageKey = PixelArt.ClothKey(Order.Type) + "_folded";
    }

    private string packageKey;
    private ClothBase pickup;

    /// <summary>Pick up the packed cloth at the counter and carry it out with both hands.</summary>
    private void TakePackage()
    {
        if (hands.IsCarrying) return;
        if (pickup != null && counter.NpcTake(pickup) != null)
        {
            pickup.AwaitingPickup = false;
            pickup.transform.localScale = Vector3.one * 0.7f;
            hands.Carry(pickup.transform, pickup.SetSorting);
            return;
        }
        if (string.IsNullOrEmpty(packageKey)) return;
        var pkg = new GameObject("Package").AddComponent<SpriteRenderer>();
        pkg.sprite = PixelArt.Get(packageKey);
        pkg.transform.localScale = Vector3.one * 0.7f;
        hands.Carry(pkg.transform, o => pkg.sortingOrder = o);
    }

    /// <summary>Leave the shop (angry when not served).</summary>
    public void Leave(bool wasServed)
    {
        if (mode == Mode.Leave) return;
        happy = wasServed;
        chair = -1;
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
