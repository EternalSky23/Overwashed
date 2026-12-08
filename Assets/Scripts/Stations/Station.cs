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

        // drop shadow = cheap depth
        Fx.AddShadow(transform, new Vector2(0.08f, -size.y * 0.5f + 0.02f), size.x * 1.05f);

        WorldText.Create(transform, new Vector2(0f, -size.y * 0.5f - 0.22f), displayTitle, 0.28f, new Color(1f, 1f, 1f, 0.9f), 30);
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

    /// <summary>True while the player is looking at this station.</summary>
    protected bool IsHighlighted => highlighted;

    public void SetHighlight(bool on)
    {
        if (highlighted == on || body == null) return;
        highlighted = on;
        body.color = on ? new Color(1f, 0.95f, 0.6f) : Color.white;
    }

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
        if (item is ClothBase c)
        {
            if (c.IsBroken && !AcceptsBroken) return $"This {c.DisplayName} is ruined - throw it in the Trash.";
            if (c.NeedsRepair && !AcceptsDefective)
                return $"The {c.DisplayName} is {DefectText(c)} - fix it at the Repair Bench first!";
            return null;
        }
        return $"Can't put that on the {title}.";
    }

    protected static string DefectText(ClothBase c) => ClothBase.DefectName(c.CurrentDefect).ToLower();

    /// <summary>Can the item in this slot be swapped with the one in the player's hands?</summary>
    protected virtual bool CanSwapOut(Slot s) => !s.IsEmpty && s.Progress <= 0f;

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
        player.Hold(outgoing);
        return true;
    }

    protected virtual Slot PreferredTakeSlot() => FirstFilledSlot();
    protected virtual Slot PreferredFreeSlot() => FreeSlot();

    public void Place(IHoldable item, Slot slot)
    {
        slot.Item = item;
        slot.ResetWork();
        item.CurrentStation = this;
        item.AttachTo(slot.Anchor, 5);
        if (item is ClothBase c) c.transform.localScale = Vector3.one * ClothBase.Size;
        OnPlaced(slot);
    }

    /// <summary>Put an item on the first free slot (used by orders, NPCs and debug tools).</summary>
    public bool ForcePlace(IHoldable item)
    {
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
