using UnityEngine;

/// <summary>
/// A front desk counter. There are two:
///  Drop-off counter (left): customers queue here with their clothes (the first one rings the bell), E takes the
///   next order and the cloth stays on the counter. The player may also park anything here.
///  Pickup counter (right, ForPickup): every cloth goes back to its customer here, bagged at the Pack station:
///   green (done, paid), or a red / yellow return bag (ruined / given back unfinished; the customer is paid
///   compensation when collecting).
///   Customers who come back before their clothes are ready queue in front of it.
/// </summary>
public class CounterStation : Station
{
    protected override float ClothSquash => 0.78f; // lying flat on the top

    /// <summary>The pickup counter: only takes deliveries.</summary>
    public bool ForPickup { get; private set; }
    private float halfWidth = 3.5f;

    public override bool KidCanReach => !ForPickup;
    protected override bool CanBasketTake(Slot slot) => !ForPickup && base.CanBasketTake(slot);
    protected override bool AcceptsDefective => true;
    protected override bool AcceptsBroken => true;

    public void InitRow(int slotCount, float spacing, float width, bool forPickup = false)
    {
        ForPickup = forPickup;
        halfWidth = width * 0.5f;
        if (!forPickup && bell == null)
        {
            // Match the bell painted on the wider drop-off countertop.
            var foot = body.sprite != null && body.sprite.texture.name == "ground_Drop-off"
                ? new Vector2(-halfWidth + 0.50f, 0.47f)
                : new Vector2(-halfWidth + 0.31f, 0.12f);
            bell = ServiceBell.Create(transform, foot, 3);
        }
        UseBoxShadow();
        // The new rear edge is 51/64 above the origin. The player's foot extends
        // 0.08 below its collider. Let the toes tuck just under the lip.
        if (ThirdPartyArt.Enabled)
        {
            const float rear = 0.72f;
            float front = Collider.offset.y - Collider.size.y * 0.5f;
            Collider.size = new Vector2(width, rear - front);
            Collider.offset = new Vector2(0f, (rear + front) * 0.5f);
        }
        // centred on the part right of the bell, in the middle of the counter top
        float left = -(slotCount - 1) * spacing * 0.5f + (ThirdPartyArt.Enabled && forPickup ? -0.18f : 0.25f);
        for (int i = 0; i < slotCount; i++)
        {
            float x = left + i * spacing;
            AddSlot(new Vector2(x, ThirdPartyArt.Enabled ? 0.35f : 0.28f), new Vector2(x, 1.0f), 0.9f);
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
        if (bell != null) bell.Ring();
        AudioManager.Play(AudioManager.Sfx.Bell, 0.9f);
        FloatingText.Spawn((Vector3)BellPosition + Vector3.up * 0.4f, "DING!", new Color(1f, 0.9f, 0.4f), 0.9f);
    }

    private ServiceBell bell;
    private WorldText hint;

    // ---- E: take the next order ----
    // taking an order is talking to the customer: the cloth goes on the counter, not into the boss's hands, so it
    // works while holding something too
    public override bool WantsWork(PlayerController player) => !ForPickup && Customer.FirstDropOff() != null;

    public override void WorkPress(PlayerController player)
    {
        if (ForPickup) { HUD.Toast("Orders are taken at the Drop-off counter on the left.", HUD.Info); return; }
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
            HUD.Toast(player.IsHolding ? "Only customers' clothes go on the Pickup counter." : "These are waiting for their customers - they are coming for them.", HUD.Info);
            return;
        }
        if (!OrderManager.Instance.CanDeliver(cloth))
        {
            HUD.Toast("The Pickup counter is full - wait for a customer to collect.", HUD.Warn);
            return;
        }
        // an order of several clothes goes back in one bag, from the Bag Hooks
        if (cloth.MultiOrder && !cloth.BundleComplete && cloth.Order != null && !cloth.Order.Closed)
        {
            HUD.Toast($"Order #{cloth.Order.Id} has {cloth.Order.Items.Count} clothes: pack each one at the <b>Pack</b> station, they go into one bag on the Bag Hooks.", HUD.Warn);
            return;
        }
        // everything leaves in a bag from the Pack station: a green one (done) or a return bag
        if (cloth.IsReturnCase && !cloth.ReturnBagged && cloth.Order != null && !cloth.Order.Closed)
        {
            HUD.Toast(cloth.IsBroken
                ? $"Bag the ruined {cloth.DisplayName} at the <b>Pack</b> station first."
                : $"The {cloth.DisplayName} is not finished. To give it back as it is, bag it at the <b>Pack</b> station (refund ${OrderManager.ReturnCharge(cloth)}).", HUD.Warn);
            return;
        }
        player.Release();
        OrderManager.Instance.Deliver(cloth, transform.position);
    }

    // ---- choose WHICH cloth: the one closest to where the player stands, shown with a marker (Station) ----

    /// <summary>Paid for / handed back: its customer is coming for it, nobody else may take it.</summary>
    private static bool Reserved(Slot s) => s.Cloth != null && s.Cloth.AwaitingPickup;

    private Slot Nearest(bool filled) => NearestToPlayer(filled, filled ? Reserved : (System.Predicate<Slot>)null);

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

    protected override void Update()
    {
        base.Update();
        if (hint == null) hint = WorldText.Create(transform, new Vector2(0f, 1.25f), "", 0.3f, new Color(1f, 0.95f, 0.6f), 31);
        hint.SetText(!ForPickup && Customer.FirstDropOff() != null ? "E: take order" : "");

        ShowPickMarker(IsHighlighted ? ActionSlot(Highlighter) : null);
    }
}
