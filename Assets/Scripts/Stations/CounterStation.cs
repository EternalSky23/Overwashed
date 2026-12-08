using UnityEngine;

/// <summary>
/// Front desk counter: customers drop their clothes here, finished clothes are delivered here.
/// </summary>
public class CounterStation : Station
{
    public override bool KidCanReach => true;
    protected override bool AcceptsDefective => true;
    protected override bool AcceptsBroken => true;

    public void InitRow(int slotCount, float spacing)
    {
        float left = -(slotCount - 1) * spacing * 0.5f;
        for (int i = 0; i < slotCount; i++)
        {
            float x = left + i * spacing;
            AddSlot(new Vector2(x, 0.12f), new Vector2(x, 0.62f), 0.9f);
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

    public bool PlaceAt(int index, IHoldable item)
    {
        if (index < 0 || index >= slots.Count || !slots[index].IsEmpty) return ForcePlace(item);
        Place(item, slots[index]);
        return true;
    }

    public override void Interact(PlayerController player)
    {
        if (player.Held is ClothBase cloth)
        {
            if (cloth.IsBroken)
            {
                HUD.Toast("This one is ruined - throw it in the trash.", HUD.Warn);
                return;
            }
            if (cloth.IsFinished && !cloth.NeedsRepair)
            {
                player.Release();
                OrderManager.Instance.Deliver(cloth, transform.position);
                return;
            }
        }
        DefaultPutOrTake(player);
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
        if (!p.IsHolding) return PreferredTakeSlot();
        if (p.Held is ClothBase c && c.IsFinished && !c.NeedsRepair) return null; // delivering, slot does not matter
        return PreferredFreeSlot() ?? PreferredTakeSlot(); // put down, or swap when full
    }

    private Transform pulsed;

    protected override void Update()
    {
        base.Update();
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
            pulsed.localScale = Vector3.one * 0.85f; // back to normal size on the counter
        pulsed = cloth;

        marker.enabled = s != null;
        if (s == null) return;
        float t = Mathf.Sin(Time.time * 7f);
        marker.transform.position = s.Anchor.position;
        marker.transform.localScale = Vector3.one * (1f + 0.06f * t);
        marker.color = s.IsEmpty ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 0.9f, 0.3f);
        if (cloth != null) cloth.localScale = Vector3.one * (0.95f + 0.05f * t); // the chosen cloth "breathes"
    }
}
