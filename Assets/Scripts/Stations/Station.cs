using System.Collections.Generic;
using UnityEngine;

/// <summary>A place on a station where one item can sit.</summary>
public class Slot
{
    public Transform Anchor;
    public IHoldable Item;
    public float Progress;   // 0..1 work / machine progress
    public bool Done;        // the station's step was applied
    public float Overdue;    // seconds since done (machines)
    public WorldBar Bar;

    public ClothBase Cloth => Item as ClothBase;
    public bool IsEmpty => Item == null || (Item as Object) == null;

    public void ResetWork()
    {
        Progress = 0f;
        Done = false;
        Overdue = 0f;
    }
}

/// <summary>
/// Base class of every interactable station.
/// Controls: Space = Interact (pick up / put down / swap / use), E or left mouse = Work (scrub, iron, fold, repair...).
/// Holding something while the station is full swaps the two items (tables, counter, work stations, finished machines).
/// </summary>
public abstract class Station : MonoBehaviour
{
    [SerializeField]
    protected string title = "Station";

    protected SpriteRenderer body;
    /// <summary>PixelArt key of the body sprite (given to Setup).</summary>
    protected string SpriteKey { get; private set; }
    protected readonly List<Slot> slots = new List<Slot>();
    private bool highlighted;

    public string Title => title;
    public BoxCollider2D Collider { get; private set; }
    public Room Room => RoomManager.RoomOf(transform.position);

    /// <summary>Is the station working right now (plays its animation when it has one)?</summary>
    public virtual bool Animating => false;
    /// <summary>A fixed frame of the station's sheet to show (StationAnimator), -1 = normal playback.</summary>
    public virtual int AnimFrame => -1;

    /// <summary>Can the kid (random event) reach clothes placed here?</summary>
    public virtual bool KidCanReach => false;

    /// <summary>Visual + collider setup. Called by GameBootstrap after AddComponent.</summary>
    public virtual void Setup(string displayTitle, string spriteKey, Vector2 size)
    {
        title = displayTitle;
        SpriteKey = spriteKey;
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = PixelArt.Get(spriteKey);
        body.sortingOrder = 1;
        StationAnimator.Attach(this, body, spriteKey);

        Collider = gameObject.AddComponent<BoxCollider2D>();
        Collider.size = size;
        Crowd.RegisterProp(body, Collider);

        // drop shadow = cheap depth
        Shadow = Fx.AddShadow(transform, new Vector2(0.08f, -size.y * 0.5f + 0.02f), size.x * 1.05f).transform;

        if (ThirdPartyArt.Enabled && this is HoldWorkStation) UseBoxShadow();
        if (!ThirdPartyArt.Enabled || body.sprite == null) return;
        // The 128px sheets have transparent margins. Align with the base at row 122,
        // using the actual pivot rather than the interaction collider.
        if (spriteKey == "handwash" && body.sprite.texture.name == "handwash_sheet")
            SetContactShadow(false, 1.28f, 0.26f, body.sprite.bounds.min.y + 6f / body.sprite.pixelsPerUnit);
        if (spriteKey == "drycleaner" && body.sprite.texture.name == "Overwashed-dry-cleaner-matched-scale")
            SetContactShadow(true, 1.39f, 0.19f, body.sprite.bounds.min.y + 6f / body.sprite.pixelsPerUnit);
    }

    protected void SetContactShadow(bool rectangular, float width, float height, float bottom)
    {
        var sr = Shadow.GetComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get(rectangular ? "shadow_box" : "shadow");
        var size = sr.sprite.bounds.size;
        Shadow.localScale = new Vector3(width / size.x, height / size.y, 1f);
        Shadow.localPosition = new Vector3(0.015f, bottom + height * 0.5f - 0.055f, 0f);
    }

    /// <summary>A box on the floor (counter, table): a thin contact band along its bottom edge instead of the round
    /// shadow (which, scaled to a long counter, stuck out far below it). Light from the top left, like the clothes.</summary>
    protected void UseBoxShadow(float showBelow = 0.2f, float h = 0.4f)
    {
        if (Shadow == null || Collider == null) return;
        var sr = Shadow.GetComponent<SpriteRenderer>();
        bool dropOff = ThirdPartyArt.Enabled && SpriteKey == "counter_h";
        sr.sprite = PixelArt.Get(dropOff ? "shadow_dropoff" : "shadow_box");
        if (ThirdPartyArt.Enabled && body.sprite != null)
        {
            // Follow the visible base, independent of the interaction collider.
            var bounds = body.sprite.bounds;
            bool legs = this is TableStation;
            float width = bounds.size.x * (dropOff ? 1f : legs ? 0.89f : 0.98f);
            float height = legs ? 0.32f : 0.18f;
            Shadow.localScale = new Vector3(width / 2f, height / 0.5f, 1f);
            Shadow.localPosition = new Vector3(dropOff ? 0f : 0.025f, bounds.min.y + height * 0.5f - 0.045f, 0f);
            return;
        }
        var size = Collider.size;
        // h: how far up it reaches behind the box (a table: up under its top, between the legs)
        Shadow.localScale = new Vector3((size.x + 0.12f) / 2f, h / 0.5f, 1f);
        Shadow.localPosition = new Vector3(0.1f, -size.y * 0.5f - showBelow + h * 0.5f, 0f);
    }

    protected Slot AddSlot(Vector2 offset, Vector2 barOffset, float barWidth = 1.1f)
    {
        var anchor = new GameObject("Slot" + slots.Count).transform;
        anchor.SetParent(transform, false);
        anchor.localPosition = offset;
        var slot = new Slot { Anchor = anchor };
        slot.Bar = WorldBar.Create(transform, barOffset, barWidth);
        slot.Bar.Show(false);
        slots.Add(slot);
        return slot;
    }

    /// <summary>True while a player is looking at this station.</summary>
    protected bool IsHighlighted => highlighted;

    private readonly List<PlayerController> lookers = new List<PlayerController>();

    /// <summary>The player looking at this station (the latest one when both are); null = nobody.</summary>
    protected PlayerController Highlighter
    {
        get
        {
            lookers.RemoveAll(p => p == null);
            return lookers.Count > 0 ? lookers[lookers.Count - 1] : null;
        }
    }

    /// <summary>The player this station acts for: the one acting right now, else the one looking at it, else P1.</summary>
    protected PlayerController Actor => PlayerController.Acting ?? Highlighter ?? PlayerController.Instance;

    public void SetHighlight(PlayerController who, bool on)
    {
        if (on) { if (!lookers.Contains(who)) lookers.Add(who); }
        else lookers.Remove(who);
        lookers.RemoveAll(p => p == null);
        bool now = lookers.Count > 0;
        if (highlighted == now || body == null) return;
        highlighted = now;
        RefreshTint();
    }

    private float alert;

    /// <summary>Orange warning tint over the station (0 = none, 1 = full), e.g. a machine about to overheat.</summary>
    protected void SetAlert(float amount)
    {
        if (Mathf.Abs(amount - alert) < 0.001f || body == null) return;
        alert = amount;
        RefreshTint();
    }

    private float scorch;

    /// <summary>Burnt look (0 = none, 1 = charred) while the station is on fire / cooling down.</summary>
    public void SetScorch(float amount)
    {
        if (Mathf.Abs(amount - scorch) < 0.001f || body == null) return;
        scorch = amount;
        RefreshTint();
    }

    private void RefreshTint()
    {
        var baseColor = highlighted ? new Color(1f, 0.95f, 0.6f) : Color.white;
        var c = Color.Lerp(baseColor, new Color(1f, 0.5f, 0.2f), alert);
        body.color = Color.Lerp(c, new Color(0.42f, 0.3f, 0.26f), scorch);
    }

    // ---------------- Fire ----------------

    private StationFire fire;

    /// <summary>Can this station catch fire (a burning dryer next to it)? Machines and tables.</summary>
    public virtual bool CanBurn => false;
    public StationFire Fire => fire;
    public bool IsBurning => fire != null && fire.Burning;
    /// <summary>Just put out: too hot to use for a moment.</summary>
    public bool IsCooling => fire != null && fire.Cooling;
    public float CoolLeft => fire != null ? fire.CoolLeft : 0f;
    /// <summary>On fire or cooling down: nobody can use it.</summary>
    public bool IsBlocked => IsBurning || IsCooling;
    /// <summary>Nothing can be put in right now for a station's own reason (a smoking dryer).</summary>
    protected virtual bool PlaceBlocked => false;

    /// <summary>Set this station on fire: every cloth on it is ruined. Returns false if it can't burn now.</summary>
    public bool Ignite(string why)
    {
        if (!CanBurn || IsBlocked) return false;
        if (fire == null) fire = StationFire.Attach(this);
        foreach (var c in new List<ClothBase>(ClothesHere())) c.Break($"{c.DisplayName} burnt in the fire on the {title}!");
        fire.Ignite();
        HUD.Toast(why, HUD.Bad);
        OnIgnited();
        return true;
    }

    protected virtual void OnIgnited() { }

    /// <summary>Number of slots, the world position of one, and the cloth on it (null when empty).</summary>
    public int SlotTotal => slots.Count;
    public Vector2 SlotWorld(int i) => slots[i].Anchor.position;
    public ClothBase ClothIn(int i) => slots[i].IsEmpty ? null : slots[i].Cloth;

    public IEnumerable<ClothBase> ClothesHere()
    {
        foreach (var s in slots)
        {
            if (!s.IsEmpty && s.Cloth != null) yield return s.Cloth;
        }
    }

    public bool HasFreeSlot()
    {
        foreach (var s in slots) if (s.IsEmpty) return true;
        return false;
    }

    public int FreeSlotCount()
    {
        int n = 0;
        foreach (var s in slots) if (s.IsEmpty) n++;
        return n;
    }

    protected Slot FreeSlot()
    {
        foreach (var s in slots) if (s.IsEmpty) return s;
        return null;
    }

    protected Slot FirstFilledSlot()
    {
        foreach (var s in slots) if (!s.IsEmpty) return s;
        return null;
    }

    // ---------------- Input entry points ----------------

    /// <summary>Space / left click when there is no work to do here.</summary>
    public virtual void Interact(PlayerController player)
    {
        DefaultPutOrTake(player);
    }

    /// <summary>True if E / left mouse should do work here (instead of a normal interact).</summary>
    public virtual bool WantsWork(PlayerController player) => false;
    public virtual void WorkPress(PlayerController player) { }
    public virtual void WorkHold(PlayerController player, float dt) { }
    public virtual void WorkRelease(PlayerController player) { }

    // ---------------- Rules ----------------

    protected virtual bool AcceptsDefective => false;
    protected virtual bool AcceptsBroken => false;
    protected virtual bool AcceptsKit => false;

    /// <summary>Why this item can not be put here, or null when it can.</summary>
    protected virtual string Rejection(IHoldable item)
    {
        if (item is UpgradeKit) return AcceptsKit ? null : "Use the upgrade kit on a machine (Space).";
        if (item is FireExtinguisher) return "Hang the extinguisher back on its stand on the left wall (Space).";
        if (item is ClothBase c)
        {
            if (c.ReturnBagged && !AcceptsBroken) return $"The {c.DisplayName} is bagged to go back - take it to the Pickup counter.";
            if (c.IsBroken && !AcceptsBroken) return $"This {c.DisplayName} is ruined - bag it at the Pack station for its customer.";
            if (c.NeedsRepair && !AcceptsDefective)
                return $"The {c.DisplayName} is {DefectText(c)} - fix it at the Fix Bench first!";
            return null;
        }
        return $"Can't put that on the {title}.";
    }

    protected static string DefectText(ClothBase c) => c.DefectList;

    /// <summary>Can the item in this slot be swapped with the one in the player's hands?</summary>
    protected virtual bool CanSwapOut(Slot s) => !s.IsEmpty && s.Progress <= 0f;

    /// <summary>Clothes the player may collect without depositing what is already in the basket.</summary>
    internal ClothBase TakeForBasket(PlayerController player)
    {
        if (IsBlocked) return null;
        Slot pick = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var candidate in slots)
        {
            if (candidate.Cloth == null || !CanBasketTake(candidate)) continue;
            float distance = ((Vector2)candidate.Anchor.position - player.Probe).sqrMagnitude;
            if (distance >= bestDistance) continue;
            pick = candidate;
            bestDistance = distance;
        }
        return pick != null ? Take(pick) as ClothBase : null;
    }

    protected virtual bool CanBasketTake(Slot slot) => slot.Done || slot.Progress <= 0f;

    // ---------------- Helpers ----------------

    protected void DefaultPutOrTake(PlayerController player)
    {
        if (player.IsHolding)
        {
            var why = Rejection(player.Held);
            if (why != null)
            {
                HUD.Toast(why, HUD.Warn);
                return;
            }
            var free = PreferredFreeSlot();
            if (free == null)
            {
                if (!TrySwap(player)) HUD.Toast($"The {title} is full.", HUD.Warn);
                return;
            }
            Place(player.Release(), free);
        }
        else
        {
            var filled = PreferredTakeSlot();
            if (filled != null) player.Hold(Take(filled));
        }
    }

    /// <summary>Swap the held item with one on this station (A-TA feedback: hands <-> table).</summary>
    protected bool TrySwap(PlayerController player)
    {
        var s = PreferredTakeSlot();
        if (s == null || !CanSwapOut(s)) return false;
        var incoming = player.Release();
        var outgoing = Take(s);
        Place(incoming, s);
        player.HoldSwap(outgoing);
        return true;
    }

    protected virtual Slot PreferredTakeSlot() => FirstFilledSlot();

    /// <summary>The drop shadow under the station (an open frame like the rack wants a flatter one).</summary>
    protected Transform Shadow { get; private set; }

    // ---- several slots in a row (counter, drying rack): Space acts on the one nearest the player, shown with a
    // pulsing corner frame ----

    private SpriteRenderer pickMarker;

    /// <summary>Filled (or free) slot nearest to where the player stands / faces; skip = slots not to offer.</summary>
    protected Slot NearestToPlayer(bool filled, System.Predicate<Slot> skip = null)
    {
        Slot best = null;
        float bestD = float.MaxValue;
        var p = Actor;
        foreach (var s in slots)
        {
            if (s.IsEmpty == filled) continue;
            if (skip != null && skip(s)) continue;
            float d = p != null ? Mathf.Abs(s.Anchor.position.x - p.Probe.x) : 0f;
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }

    /// <summary>Frame the slot Space would act on (null = none). Call every frame from Update.</summary>
    protected void ShowPickMarker(Slot s)
    {
        if (pickMarker == null)
        {
            // bright corner frame drawn over the chosen cloth (an arrow above it would sit on the player);
            // a child, so it is drawn with the station (its SortingGroup), above the clothes on it
            pickMarker = new GameObject("PickFrame").AddComponent<SpriteRenderer>();
            pickMarker.transform.SetParent(transform, false);
            pickMarker.sprite = PixelArt.Get("select_frame");
            pickMarker.sortingOrder = 20;
        }
        pickMarker.enabled = s != null;
        if (s == null) return;
        float t = Mathf.Sin(Time.time * 7f);
        pickMarker.transform.position = s.Anchor.position;
        Vector3 frameScale = Vector3.one;
        if (ThirdPartyArt.Enabled && this is CounterStation)
        {
            frameScale = new Vector3(0.84f, 0.56f, 1f);
        }
        pickMarker.transform.localScale = frameScale * (1f + 0.06f * t);
        pickMarker.color = s.IsEmpty ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 0.9f, 0.3f);
    }
    protected virtual Slot PreferredFreeSlot() => FreeSlot();

    /// <summary>A cloth put here lies on a surface (gets a contact shadow); not on a rack, in water or in a machine.</summary>
    protected virtual bool ClothLiesFlat => true;
    /// <summary>Vertical squash of a cloth lying here (1 = as drawn).</summary>
    protected virtual float ClothSquash => 1f;

    public void Place(IHoldable item, Slot slot)
    {
        slot.Item = item;
        slot.ResetWork();
        item.CurrentStation = this;
        item.AttachTo(slot.Anchor, 5);
        if (item is ClothBase c)
        {
            float size = ClothBase.Size, squash = ClothSquash;
            if (ThirdPartyArt.Enabled)
            {
                if (this is TableStation) { size = 1.08f; squash = 0.64f; }
                else if (this is HoldWorkStation work)
                {
                    size = work.IsPack ? HoldWorkStation.PackClothSize : 0.98f;
                    squash = 0.61f;
                }
                else if (this is CounterStation counter)
                {
                    size = counter.ForPickup || c.IsFinished || c.ReturnBagged ? ClothBase.Size : 0.98f;
                    squash = 0.62f;
                }
            }
            if (ThirdPartyArt.Enabled && (c.IsFinished || c.ReturnBagged))
                size = Mathf.Min(size, ClothBase.Size);
            c.transform.localScale = new Vector3(size, size * squash, 1f);
            float badge = ClothBase.Size / size;
            c.SetBadgeTransform(Quaternion.identity, new Vector3(badge, badge / squash, 1f));
            c.SetResting(ClothLiesFlat);
        }
        OnPlaced(slot);
    }

    /// <summary>Put an item on the first free slot (used by orders, NPCs and debug tools).</summary>
    public bool ForcePlace(IHoldable item)
    {
        if (IsBlocked || PlaceBlocked) return false;
        var free = FreeSlot();
        if (free == null) return false;
        Place(item, free);
        return true;
    }

    protected IHoldable Take(Slot slot)
    {
        var item = slot.Item;
        slot.Item = null;
        slot.ResetWork();
        slot.Bar.Show(false);
        if (item != null) item.Detach();
        OnTaken(slot);
        return item;
    }

    /// <summary>NPC helper: take the item from the given slot index.</summary>
    public IHoldable NpcTake(ClothBase cloth)
    {
        if (IsBlocked) return null;
        foreach (var s in slots)
        {
            if (!s.IsEmpty && s.Item == (IHoldable)cloth) return Take(s);
        }
        return null;
    }

    protected virtual void OnPlaced(Slot slot) { }
    protected virtual void OnTaken(Slot slot) { }

    protected virtual void Update()
    {
        // Clean up slots whose item was destroyed elsewhere
        foreach (var s in slots)
        {
            if (s.Item != null && (s.Item as Object) == null)
            {
                s.Item = null;
                s.ResetWork();
                s.Bar.Show(false);
            }
        }
    }
}
