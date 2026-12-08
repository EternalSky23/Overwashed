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

    protected override Slot PreferredTakeSlot()
    {
        // take the most urgent order first
        Slot best = null;
        float bestTime = float.MaxValue;
        foreach (var s in slots)
        {
            if (s.IsEmpty) continue;
            float t = s.Cloth != null && s.Cloth.Order != null ? s.Cloth.Order.TimeLeft : float.MaxValue - 1f;
            if (t < bestTime)
            {
                bestTime = t;
                best = s;
            }
        }
        return best;
    }
}
