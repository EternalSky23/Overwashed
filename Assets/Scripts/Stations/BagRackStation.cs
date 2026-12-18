using UnityEngine;

/// <summary>
/// The Bag Hooks, next to the Pack station: where the clothes of an order of several wait for each other (an order of
/// one never comes here: packed, it goes straight to the Pickup counter). When the first cloth of such an order is
/// packed its bag goes on a free hook; the next ones of the same order go into that bag. Over each hook: the order's
/// number in its colour and a dot per cloth (filled when it is in); when all are in it says READY and the bag can be
/// taken to the Pickup counter (one trip for the whole order, with a bonus). Three hooks: with all three taken, a
/// packed bag waits on the Pack station until the player hangs it here by hand.
/// </summary>
public class BagRackStation : Station
{
    public static BagRackStation Instance { get; private set; }

    private const int Hooks = 3;
    private const int MaxPips = 3;
    private const float HookGap = 11f / 16f; // room for "READY" over each hook
    private WorldText[] hookText;
    private SpriteRenderer[,] pips;
    private float[] sparkleAt;

    public override bool KidCanReach => false;
    protected override bool ClothLiesFlat => false; // hanging on a hook
    protected override bool AcceptsDefective => true;
    protected override bool AcceptsBroken => true;

    public void Init()
    {
        Instance = this;
        hookText = new WorldText[Hooks];
        pips = new SpriteRenderer[Hooks, MaxPips];
        sparkleAt = new float[Hooks];
        for (int i = 0; i < Hooks; i++)
        {
            float x = (i - 1) * HookGap;
            AddSlot(new Vector2(x, -0.12f), new Vector2(x, 0.95f), 0.45f);
            // the order number over the hook, a dot per cloth under the bag
            hookText[i] = WorldText.Create(transform, new Vector2(x, 0.82f), "", 0.22f, Color.white, 31);
            for (int k = 0; k < MaxPips; k++)
            {
                var pip = new GameObject("Pip").AddComponent<SpriteRenderer>();
                pip.transform.SetParent(transform, false);
                pip.sprite = PixelArt.Get("pip");
                pip.sortingOrder = 30;
                pip.enabled = false;
                pips[i, k] = pip;
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private Slot HookFor(Order o)
    {
        if (o == null) return null;
        foreach (var s in slots) if (!s.IsEmpty && s.Cloth != null && s.Cloth.Order == o) return s;
        return null;
    }

    /// <summary>This order already has an open bag on the rack (its next cloth needs no new bag).</summary>
    public bool HasBagFor(Order o) => HookFor(o) != null;

    /// <summary>A packed cloth that can be hung here (its own bag: not one with others inside yet).</summary>
    public static bool IsPackedMulti(ClothBase c)
        => c != null && c.MultiOrder && c.BagCarrier == null && c.BundleCount == 1 && (c.ReturnBagged || (c.IsFinished && !c.NeedsRepair));

    /// <summary>Its order already has a bag here, or a hook is free.</summary>
    public bool CanTake(ClothBase c) => c != null && (HookFor(c.Order) != null || HasFreeSlot());

    /// <summary>Open bags of how many clothes / how many are in (for the order card), 0 when it has none here.</summary>
    public int PackedOf(Order o)
    {
        var s = HookFor(o);
        return s != null ? s.Cloth.BundleCount : 0;
    }

    /// <summary>A cloth of an order of several was just packed (the Pack station hands it over): into its order's
    /// bag, or on a free hook as the first one. False when there is no room.</summary>
    public bool Collect(ClothBase c)
    {
        var hook = HookFor(c.Order);
        if (hook != null) hook.Cloth.AddToBag(c);
        else
        {
            var free = FreeSlot();
            if (free == null) return false;
            Place(c, free);
            c.transform.localScale = Vector3.one * ClothBase.Size * 0.72f; // smaller bags side by side on the hooks
            hook = free;
        }
        var bag = hook.Cloth;
        Pop.On(bag.transform, 0.25f);
        if (bag.BundleComplete)
        {
            Fx.Burst(hook.Anchor.position, HUD.Good, 14, 2.4f);
            FloatingText.Spawn(hook.Anchor.position + Vector3.up * 0.7f, "READY!", HUD.Good, 1.3f);
            AudioManager.Play(AudioManager.Sfx.Deliver, 0.6f, 1.6f);
            HUD.Toast($"Order #{bag.Order.Id} is READY: all {bag.Order.Items.Count} clothes in one bag! Take it from the Bag Hooks to the Pickup counter.", HUD.Good);
        }
        else
        {
            HUD.Toast($"Order #{bag.Order.Id}: {bag.BundleCount} of {bag.Order.Items.Count} clothes in its bag on the Bag Hooks - still missing: {Missing(bag)}.", HUD.Info);
        }
        return true;
    }

    /// <summary>"Shirt, Sweater": what is not in the bag yet.</summary>
    private static string Missing(ClothBase bag)
    {
        var names = new System.Collections.Generic.List<string>();
        foreach (var c in bag.Order.Items)
        {
            if (c == null || c == bag || c.BagCarrier == bag) continue;
            names.Add(c.DisplayName);
        }
        return string.Join(", ", names);
    }

    public override void Interact(PlayerController player)
    {
        if (player.IsHolding)
        {
            // a packed cloth of an order of several (it waited on the Pack station): into its order's bag, or on a
            // free hook
            if (player.Held is ClothBase held && IsPackedMulti(held))
            {
                if (CanTake(held)) { Collect((ClothBase)player.Release()); return; }
                HUD.Toast("All three hooks are taken. Take a READY bag to the Pickup counter to free one.", HUD.Warn);
                AudioManager.Play(AudioManager.Sfx.Beep, 0.5f, 0.8f);
                return;
            }
            if (player.Held is ClothBase single && single.Order != null && !single.MultiOrder)
                HUD.Toast("Only orders of several clothes wait here. This one goes straight to the Pickup counter once it is packed.", HUD.Info);
            else
                HUD.Toast("Bags of orders with several clothes wait here. Pack each cloth at the Pack station.", HUD.Info);
            return;
        }
        var s = NearestToPlayer(true);
        if (s == null) return;
        var bag = s.Cloth;
        if (!bag.BundleComplete)
        {
            HUD.Toast($"Order #{bag.Order.Id}: only {bag.BundleCount} of {bag.Order.Items.Count} clothes are in the bag - still missing: {Missing(bag)}.", HUD.Warn);
            return;
        }
        player.Hold(Take(s));
    }

    // Bags on the rack still use the normal pickup interaction and its completeness checks.
    protected override bool CanBasketTake(Slot slot) => false;

    protected override void Update()
    {
        base.Update();
        // over each hook the order's number in its colour, under the bag a dot per cloth (filled when it is in);
        // when all are in: READY, bobbing, with a sparkle now and then
        for (int i = 0; i < slots.Count && i < Hooks; i++)
        {
            var c = slots[i].IsEmpty ? null : slots[i].Cloth;
            var at = slots[i].Anchor.localPosition;
            if (c == null || c.Order == null)
            {
                hookText[i].SetText("");
                for (int k = 0; k < MaxPips; k++) pips[i, k].enabled = false;
                continue;
            }
            bool ready = c.BundleComplete;
            float bob = ready ? Mathf.Abs(Mathf.Sin(Time.time * 4f + i)) * 0.06f : 0f;
            hookText[i].transform.localPosition = new Vector2(at.x, 0.82f + bob);
            hookText[i].SetText(ready ? "READY" : $"#{c.Order.Id}");
            hookText[i].SetColor(ready ? HUD.Good : Color.Lerp(c.Order.TagColor, Color.white, 0.3f));
            int n = Mathf.Min(MaxPips, c.Order.Items.Count);
            for (int k = 0; k < MaxPips; k++)
            {
                var pip = pips[i, k];
                pip.enabled = k < n;
                if (!pip.enabled) continue;
                pip.transform.localPosition = new Vector2(at.x + (k - (n - 1) * 0.5f) * 0.17f, -0.62f);
                bool filled = k < c.BundleCount;
                pip.color = ready ? HUD.Good : filled ? Color.Lerp(c.Order.TagColor, Color.white, 0.15f) : new Color(0.25f, 0.2f, 0.25f, 0.55f);
            }
            if (ready && Time.time >= sparkleAt[i])
            {
                sparkleAt[i] = Time.time + 1.4f;
                Fx.Burst(slots[i].Anchor.position + Vector3.down * 0.8f, HUD.Good, 4, 1.2f);
            }
        }
        var who = Highlighter;
        ShowPickMarker(IsHighlighted && who != null && !who.IsHolding ? NearestToPlayer(true) : null);
    }
}
