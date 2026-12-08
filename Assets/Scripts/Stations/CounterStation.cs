using UnityEngine;

/// <summary>
/// A front desk counter. There are two:
///  Drop-off counter (left): customers queue here with their clothes (the first one rings the bell), E takes the
///   next order and the cloth stays on the counter. The player may also park anything here.
///  Pickup counter (right, ForPickup): finished clothes are delivered here and wait for their customers; customers
///   who come back before their clothes are ready queue in front of it.
/// </summary>
public class CounterStation : Station
{
    /// <summary>The pickup counter: only takes deliveries.</summary>
    public bool ForPickup { get; private set; }
    private float halfWidth = 3.5f;

    public override bool KidCanReach => !ForPickup;
    protected override bool AcceptsDefective => true;
    protected override bool AcceptsBroken => true;

    public void InitRow(int slotCount, float spacing, float width, bool forPickup = false)
    {
        ForPickup = forPickup;
        halfWidth = width * 0.5f;
        // centred on the part right of the bell, in the middle of the counter top
        float left = -(slotCount - 1) * spacing * 0.5f + 0.25f;
        for (int i = 0; i < slotCount; i++)
        {
            float x = left + i * spacing;
            AddSlot(new Vector2(x, 0.28f), new Vector2(x, 1.0f), 0.9f);
        }
    }

    /// <summary>World position of a slot (customers walk to it).</summary>
    public Vector2 SlotPosition(int index) => slots[Mathf.Clamp(index, 0, slots.Count - 1)].Anchor.position;
    public int SlotCount => slots.Count;

    /// <summary>Index of a free slot, -1 when the counter is full.</summary>
    public int FreeSlotIndex()
    {
        for (int i = 0; i < slots.Count; i++) if (slots[i].IsEmpty) return i;
        return -1;
    }

    /// <summary>Free slot closest to world x, -1 when the counter is full.</summary>
    public int FreeSlotNear(float x)
    {
        int best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsEmpty) continue;
            float d = Mathf.Abs(slots[i].Anchor.position.x - x);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>The bell drawn at the left end of the counter sprite.</summary>
    public Vector2 BellPosition => (Vector2)transform.position + new Vector2(-halfWidth + 0.3f, 0.3f);

    public void RingBell()
    {
        AudioManager.Play(AudioManager.Sfx.Bell, 0.9f);
        FloatingText.Spawn((Vector3)BellPosition + Vector3.up * 0.4f, "DING!", new Color(1f, 0.9f, 0.4f), 0.9f);
    }

    private WorldText hint;

    // ---- E: take the next order ----
    public override bool WantsWork(PlayerController player) => !ForPickup && !player.IsHolding && Customer.FirstDropOff() != null;

    public override void WorkPress(PlayerController player)
    {
        if (ForPickup) { HUD.Toast("Orders are taken at the Drop-off counter on the left.", HUD.Info); return; }
        if (player.IsHolding) { HUD.Toast("Put down what you are holding to take an order.", HUD.Info); return; }
        if (Customer.FirstDropOff() == null) { HUD.Toast("Nobody is waiting to drop off clothes.", HUD.Info); return; }
        OrderManager.Instance.AcceptNext();
    }

    public bool PlaceAt(int index, IHoldable item)
    {
        if (index < 0 || index >= slots.Count || !slots[index].IsEmpty) return ForcePlace(item);
        Place(item, slots[index]);
        return true;
    }

    public override void Interact(PlayerController player)
    {
        if (!ForPickup)
        {
            // the drop-off counter holds anything; packed clothes are delivered at the pickup counter
            bool packed = player.Held is ClothBase c && c.IsFinished && !c.NeedsRepair && !c.IsBroken;
            DefaultPutOrTake(player);
            if (packed && !player.IsHolding) HUD.Toast("Parked here. Deliver packed clothes at the <b>Pickup</b> counter on the right.", HUD.Info);
            return;
        }

        if (!(player.Held is ClothBase cloth))
        {
            HUD.Toast(player.IsHolding ? "Only packed clothes go on the Pickup counter." : "These are paid for - their customers are coming for them.", HUD.Info);
            return;
        }
        if (cloth.IsBroken) { HUD.Toast("This one is ruined - throw it in the trash.", HUD.Warn); return; }
        if (!cloth.IsFinished || cloth.NeedsRepair)
        {
            HUD.Toast("Not ready yet - only packed clothes go on the Pickup counter.", HUD.Warn);
            return;
        }
        if (!OrderManager.Instance.CanDeliver(cloth))
        {
            HUD.Toast("The Pickup counter is full - wait for a customer to collect.", HUD.Warn);
            return;
        }
        player.Release();
        OrderManager.Instance.Deliver(cloth, transform.position);
    }

    // ---- choose WHICH cloth: the one closest to where the player stands, shown with a marker ----

    private SpriteRenderer marker;

    private static Vector2? PlayerPoint => PlayerController.Instance != null ? PlayerController.Instance.Probe : (Vector2?)null;

    private Slot Nearest(bool filled)
    {
        Slot best = null;
        float bestD = float.MaxValue;
        var pp = PlayerPoint;
        foreach (var s in slots)
        {
            if (s.IsEmpty == filled) continue;
            if (filled && s.Cloth != null && s.Cloth.AwaitingPickup) continue; // paid for, the customer is coming for it
            float d = pp.HasValue ? Mathf.Abs(s.Anchor.position.x - pp.Value.x) : 0f;
            if (d < bestD) { bestD = d; best = s; }
        }
        return best;
    }

    /// <summary>A delivered cloth stays on the counter until its customer walks over and takes it.</summary>
    public bool PlaceForPickup(ClothBase cloth)
    {
        var s = Nearest(false);
        if (s == null) return false;
        Place(cloth, s);
        cloth.AwaitingPickup = true;
        return true;
    }

    /// <summary>Space takes the cloth nearest to the player (not just the first one).</summary>
    protected override Slot PreferredTakeSlot() => Nearest(true);
    protected override Slot PreferredFreeSlot() => Nearest(false);

    /// <summary>The slot Space would act on right now, or null.</summary>
    private Slot ActionSlot(PlayerController p)
    {
        if (p == null) return null;
        if (ForPickup) return null; // deliveries pick their own slot, paid clothes cannot be taken
        if (!p.IsHolding) return PreferredTakeSlot();
        if (p.Held is ClothBase c && c.IsFinished && !c.NeedsRepair) return null; // delivering, slot does not matter
        return PreferredFreeSlot() ?? PreferredTakeSlot(); // put down, or swap when full
    }

    private Transform pulsed;

    protected override void Update()
    {
        base.Update();
        if (hint == null) hint = WorldText.Create(transform, new Vector2(0f, 1.25f), "", 0.3f, new Color(1f, 0.95f, 0.6f), 31);
        hint.SetText(!ForPickup && Customer.FirstDropOff() != null ? "E: take order" : "");

        if (marker == null)
        {
            // bright corner frame drawn over the chosen cloth (an arrow above it would sit on the player)
            marker = new GameObject("PickFrame").AddComponent<SpriteRenderer>();
            marker.sprite = PixelArt.Get("select_frame");
            marker.sortingOrder = 9;
        }
        var s = IsHighlighted ? ActionSlot(PlayerController.Instance) : null;
        var cloth = s != null && !s.IsEmpty ? s.Item.transform : null;
        if (pulsed != null && pulsed != cloth && pulsed.parent != null && pulsed.parent.parent == transform)
            pulsed.localScale = Vector3.one * ClothBase.Size; // back to normal size
        pulsed = cloth;

        marker.enabled = s != null;
        if (s == null) return;
        float t = Mathf.Sin(Time.time * 7f);
        marker.transform.position = s.Anchor.position;
        marker.transform.localScale = Vector3.one * (1f + 0.06f * t);
        marker.color = s.IsEmpty ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 0.9f, 0.3f);
        if (cloth != null) cloth.localScale = Vector3.one * ClothBase.Size * (1.06f + 0.06f * t); // the chosen cloth "breathes"
    }
}
