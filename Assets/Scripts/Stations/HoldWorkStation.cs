using UnityEngine;

/// <summary>
/// Fix Bench / Pack station: place a cloth, then HOLD E / left mouse until the bar fills.
/// The Pack station is where EVERY cloth leaves the workshop: a finished one is folded and put in a green bag;
/// a ruined one, or one the player gives up on, is only bagged (quicker: returnBagTime) in a red / yellow return
/// bag, and its customer is paid compensation at the Pickup counter.
/// A hired helper (Folder) can also work here, more slowly (see Assistant); it never decides to give one back.
/// The Fix Bench takes every cloth with a problem, and each problem has its own tool (FixTool):
/// a stain (or a set-in stain) is sprayed with detergent, then scrubbed with the brush; mold is wiped off with the
/// sponge; a scorch or singe (iron, dryer) is sewn up with the needle; wrinkles and a shrunk cloth are steamed back
/// into shape; a faded cloth is re-dyed. A cloth with a defect and a stain is fixed first, then scrubbed.
/// </summary>
public class HoldWorkStation : Station
{
    public enum Job { Step, Fix }

    [SerializeField] private ProcessStep step = ProcessStep.StainRemoval;
    [SerializeField] private float duration = 2f;
    [SerializeField] private Job job = Job.Step;
    private Slot slot;
    private WorldText hint;
    private float playerWorkedAt = -10f;
    private static readonly Vector2 SlotBase = new Vector2(0f, 0.05f);
    internal const float PackClothSize = 0.93f;
    private int foldStage;
    private float foldPop;
    private FoldView foldView;

    // fix bench, a stain: a brush scrubs the stain, foam builds up, the stain fades
    private SpriteRenderer brush, brushShadow;
    private readonly System.Collections.Generic.List<SpriteRenderer> foam = new System.Collections.Generic.List<SpriteRenderer>();
    private static readonly Vector2 BrushRest = new Vector2(0f, -0.62f); // on the front of the table, below the mat
    private float lastWorkAt = -10f;
    private bool hadFoam;

    private float repairDuration = 2f;

    // fix bench, a defect: a needle sews a line of stitches across the cloth
    private SpriteRenderer needle, needleShadow;
    private readonly System.Collections.Generic.List<SpriteRenderer> stitches = new System.Collections.Generic.List<SpriteRenderer>();
    private static readonly Vector2 NeedleRest = new Vector2(-0.72f, 0.47f); // in the pin cushion
    private const int StitchCount = 7;
    private bool foldHid;

    public override bool KidCanReach => true;
    protected override float ClothSquash => 0.78f; // lying flat on the mat, like on a table
    public ProcessStep Step => step;
    /// <summary>The Fix Bench: stains and defects are both fixed here.</summary>
    public bool IsFixBench => job == Job.Fix;
    /// <summary>Fix Bench, the cloth on it has a defect: it is mended (needle) before any stain is scrubbed.</summary>
    private bool Mending => IsFixBench && slot != null && !slot.IsEmpty && slot.Cloth != null && slot.Cloth.NeedsRepair && !slot.Cloth.NextFixIsStain;
    /// <summary>Scrubbing a stain (the Fix Bench with no defect on the cloth).</summary>
    private bool Scrubbing => Tool == FixTool.Stain;

    /// <summary>The Fix Bench's tools, one for each kind of problem.</summary>
    public enum FixTool { None, Stain, Mold, Sew, Steam, Dye }

    /// <summary>The tool the cloth on the Fix Bench needs now.</summary>
    public FixTool Tool
    {
        get
        {
            if (!IsFixBench || slot == null || slot.IsEmpty || slot.Cloth == null) return FixTool.None;
            var c = slot.Cloth;
            if (c.NextFixIsStain) return FixTool.Stain;
            return c.NeedsRepair ? ToolFor(c.CurrentDefect) : FixTool.None;
        }
    }

    public static FixTool ToolFor(Defect d)
    {
        switch (d)
        {
            case Defect.SetStain: return FixTool.Stain;
            case Defect.Moldy: return FixTool.Mold;
            case Defect.Burnt:
            case Defect.Overheated: return FixTool.Sew;
            case Defect.Wrinkled:
            case Defect.Shrunk: return FixTool.Steam;
            case Defect.Faded: return FixTool.Dye;
            default: return FixTool.None;
        }
    }

    /// <summary>What holding E does with that tool (the hint over the bench).</summary>
    private static string ToolHint(FixTool t)
    {
        switch (t)
        {
            case FixTool.Stain: return "Hold E: spray & scrub";
            case FixTool.Mold: return "Hold E: wipe the mold";
            case FixTool.Sew: return "Hold E: sew it up";
            case FixTool.Steam: return "Hold E: steam it";
            case FixTool.Dye: return "Hold E: re-dye";
            default: return "Hold E / Mouse";
        }
    }

    /// <summary>A stain: the first part of the job is spraying detergent on it, then it is scrubbed.</summary>
    private const float SprayShare = 0.3f;
    protected override bool AcceptsDefective => IsFixBench || IsPack;
    protected override bool AcceptsBroken => IsPack;

    /// <summary>The Pack station (the last step: fold &amp; bag, or bag a return).</summary>
    public bool IsPack => job == Job.Step && step == ProcessStep.Fold;

    /// <summary>The cloth here goes back in a return bag (ruined, damaged or not done) instead of being folded.</summary>
    public bool ReturnJob => IsPack && !slot.IsEmpty && slot.Cloth != null && slot.Cloth.IsReturnCase && NextIsNotFold(slot.Cloth);

    /// <summary>Folding is not its next step (a stain still on it does not count: folding it then sets the stain).</summary>
    private static bool NextIsNotFold(ClothBase c)
    {
        if (c.IsBroken || c.NeedsRepair) return true;
        var proc = c.GetProcedure();
        return c.StepIndex >= proc.Length || proc[c.StepIndex] != ProcessStep.Fold;
    }
    /// <summary>A finished cloth is folded (duration) and then bagged (returnBagTime); a return is only bagged.</summary>
    private float JobDuration => Mending ? repairDuration : ReturnJob ? GameData.Balance.returnBagTime : duration + (IsPack ? GameData.Balance.returnBagTime : 0f);
    /// <summary>Share of a finished cloth's pack job spent folding (the rest is bagging).</summary>
    private float FoldShare => duration / (duration + GameData.Balance.returnBagTime);

    // Pack station: the bag going on (BagAnim)
    private Transform bagRoot;
    private SpriteRenderer bagFilm, bagRim;
    private SpriteMask bagMask;
    private bool bagTied;
    private ClothBase bagCloth; // the cloth the bag is going on (its red X is hidden meanwhile)
    private const float BagW = 20f / 16f, BagH = 22f / 16f; // PixelArt.Bag, in cloth units

    public void Init(ProcessStep workStep, float workDuration)
    {
        step = workStep;
        duration = workDuration;
        // Keep the garment, tool effects, fold flaps and bag on one surface anchor.
        Vector2 surface = SlotBase;
        if (ThirdPartyArt.Enabled)
            surface = IsPack ? new Vector2(0.28f, 0.48f) : new Vector2(0.24f, 0.01f);
        slot = IsPack && ThirdPartyArt.Enabled
            ? AddSlot(surface, new Vector2(0.31f, 0.94f), 0.9f)
            : AddSlot(surface, new Vector2(0f, 0.85f));
        hint = WorldText.Create(transform, new Vector2(0f, IsPack && ThirdPartyArt.Enabled ? 1.37f : 1.12f), "", 0.24f, Color.white, 31);
        if (IsPack)
        {
            BagStock = GameData.Balance.bagMax;
            // Keep the stock indicator above the box, clear of the folding area.
            var icon = new GameObject("BagBox").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(transform, false);
            icon.transform.localPosition = BagIconPos;
            icon.transform.localScale = Vector3.one * 0.62f;
            icon.sprite = PixelArt.Get("bag_supply");
            icon.sortingOrder = 2;
            bagIcon = icon;
            bagText = WorldText.Create(transform, BagIconPos + new Vector2(0f, ThirdPartyArt.Enabled ? 0.34f : 0.6f), "", 0.28f, Color.white, 31);
        }
    }

    // ---------------- Bags (Pack station) ----------------

    private static Vector2 BagIconPos => ThirdPartyArt.Enabled ? new Vector2(-0.50f, 0.77f) : new Vector2(-1.02f, -0.3f);
    private SpriteRenderer bagIcon;
    private WorldText bagText;
    private float refillProgress;

    /// <summary>New bags left on the Pack station.</summary>
    public int BagStock { get; private set; }
    public bool OutOfBags => IsPack && BagStock <= 0;
    /// <summary>Low enough on bags to open a new pack (hold E with nothing to pack, or when out of bags).</summary>
    public bool CanRefill => IsPack && BagStock <= GameData.Balance.bagLowWarn;

    /// <summary>Packing this cloth takes a new bag (not when its order already has an open bag on the Bag Hooks).</summary>
    private bool NeedsNewBag(ClothBase c)
        => IsPack && !(c.MultiOrder && BagRackStation.Instance != null && BagRackStation.Instance.HasBagFor(c.Order));

    private bool NoBagFor(ClothBase c) => BagStock <= 0 && NeedsNewBag(c);

    /// <summary>Hold E here now opens a new pack of bags: low on bags, and nothing that can be packed is on the table.</summary>
    private bool RefillJob
    {
        get
        {
            if (!CanRefill) return false;
            if (slot.IsEmpty || slot.Cloth == null) return true;
            return !PackWork(slot.Cloth);
        }
    }

    /// <summary>Tests and screenshots: packing uses no bags (the bag tests turn this off).</summary>
    public static bool DebugInfiniteBags;

    private void UseBag()
    {
        if (DebugInfiniteBags) return;
        BagStock = Mathf.Max(0, BagStock - 1);
        if (BagStock == 0) HUD.Toast($"That was the last bag! Hold E at the Pack station to open a new pack (${GameData.Balance.bagPackCost}).", HUD.Warn);
    }

    private void AddRefill(float dt)
    {
        refillProgress += dt / GameData.Balance.bagRefillTime;
        if (refillProgress < 1f) return;
        refillProgress = 0f;
        Refill();
    }

    /// <summary>A new pack of bags opened: back up to full, for its price.</summary>
    public void Refill()
    {
        int added = GameData.Balance.bagMax - BagStock;
        int cost = GameData.Balance.bagPackCost;
        BagStock = GameData.Balance.bagMax;
        if (GameManager.Instance != null) GameManager.Instance.ModifyCash(-cost);
        var at = transform.position + (Vector3)BagIconPos;
        Fx.Burst(at, new Color(0.6f, 0.9f, 0.65f), 10, 2f);
        Pop.On(bagIcon.transform, 0.3f);
        FloatingText.Spawn(at + Vector3.up * 0.9f, $"+{added} bags  -${cost}", HUD.Warn, 1.3f);
        AudioManager.Play(AudioManager.Sfx.Fold, 0.7f, 1.4f);
        HUD.Toast($"Opened a new pack of bags: {BagStock} bags (-${cost}).", HUD.Info);
    }

    public void DebugSetBags(int n) => BagStock = Mathf.Clamp(n, 0, GameData.Balance.bagMax);

    private void UpdateBagCounter()
    {
        if (bagText == null) return;
        int low = GameData.Balance.bagLowWarn;
        bagText.SetText("x" + BagStock);
        bool blink = BagStock == 0 && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
        bagText.SetColor(BagStock == 0 ? (blink ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.55f, 0.5f))
                         : BagStock <= low ? new Color(1f, 0.85f, 0.3f) : Color.white);
        int max = GameData.Balance.bagMax;
        if (BagStock <= 0) bagIcon.sprite = PixelArt.Get("bag_supply_empty");
        else if (BagStock >= max) bagIcon.sprite = PixelArt.Get("bag_supply");
        else
        {
            // Keep the low box in sync with the refill prompt. Older packs have only full and empty.
            string key = BagStock <= low ? "bag_supply_low"
                : BagStock * 3 <= max * 2 ? "bag_supply_half" : "bag_supply_near_full";
            bagIcon.sprite = ThirdPartyArt.TryGetIcon(key) ?? PixelArt.Get("bag_supply");
        }
    }

    /// <summary>The Fix Bench: stainTime to scrub a stain off, repairTime to mend a defect.</summary>
    public void InitFix(float stainTime, float repairTime)
    {
        job = Job.Fix;
        repairDuration = repairTime;
        Init(ProcessStep.StainRemoval, stainTime);
    }

    /// <summary>A cloth of an order of several, and the Bag Hooks has no bag of its order and no free hook (it can still
    /// be packed: the bag then waits on the Pack station until the player hangs it on the rack).</summary>
    private static bool RackFull(ClothBase c) => c.MultiOrder && BagRackStation.Instance != null && !BagRackStation.Instance.CanTake(c);

    private bool HasValidCloth => !slot.IsEmpty && slot.Cloth != null && (IsPack || !slot.Cloth.IsBroken);

    /// <summary>Work a helper may do: not bagging an unfinished cloth (giving it back is the player's call).</summary>
    public bool HasWork => WantsWork(null) && (!ReturnJob || slot.Cloth.IsBroken || slot.Progress > 0f);
    /// <summary>Progress of the current job (0 - 1).</summary>
    public float WorkProgress => slot != null ? slot.Progress : 0f;

    /// <summary>Pack station: this cloth can be packed now.</summary>
    private bool PackWork(ClothBase c)
    {
        if (c.ReturnBagged || c.AwaitingPickup) return false;
        if (NoBagFor(c)) return false;  // out of bags
        if (c.IsBroken || c.NeedsRepair) return true; // bag it to go back
        return !c.IsFinished && c.Order != null && !c.Order.Closed;
    }

    public override bool WantsWork(PlayerController player)
    {
        // Pack, low on bags: the player can open a new pack (it costs money, so the Folder never does)
        if (IsPack && player != null && RefillJob) return true;
        if (!HasValidCloth) return false;
        var c = slot.Cloth;
        if (IsFixBench) return c.NeedsRepair || c.IsStained;
        if (IsPack) return PackWork(c);
        if (c.NeedsRepair) return false;
        if (step == ProcessStep.StainRemoval) return c.IsStained;
        return !c.IsFinished;
    }

    public override void WorkPress(PlayerController player)
    {
        if (IsPack && player != null && RefillJob)
        {
            if (refillProgress <= 0f)
                HUD.Toast($"Opening a new pack of bags (${GameData.Balance.bagPackCost}) - keep holding.", HUD.Info);
            AudioManager.Play(AudioManager.Sfx.Fold, 0.6f, 1.3f, 0.05f);
            return;
        }
        if (WantsWork(player))
        {
            if (ReturnJob && !slot.Cloth.IsBroken && slot.Progress <= 0f && player != null)
                HUD.Toast($"Not finished: bagging the {slot.Cloth.DisplayName} to give it back as it is. Its customer gets a ${OrderManager.ReturnCharge(slot.Cloth)} refund. Let go to stop.", HUD.Warn);
            AudioManager.Play(Scrubbing ? AudioManager.Sfx.Stain : AudioManager.Sfx.Fold, 0.7f, 1f, 0.05f);
            return;
        }
        if (!HasValidCloth) return;
        if (IsPack && slot.Cloth.ReturnBagged) { HUD.Toast("Already bagged - take it to the Pickup counter.", HUD.Info); return; }
        if (IsPack && slot.Cloth.IsFinished && BagRackStation.IsPackedMulti(slot.Cloth))
        { HUD.Toast("Packed - the Bag Hooks was full. Pick the bag up and hang it on a free hook.", HUD.Info); return; }
        if (IsPack && NoBagFor(slot.Cloth) && !slot.Cloth.IsFinished)
        {
            HUD.Toast($"Out of bags! Hold E here to open a new pack (${GameData.Balance.bagPackCost}).", HUD.Bad);
            AudioManager.Play(AudioManager.Sfx.Beep, 0.5f, 0.8f);
            return;
        }
        if (IsFixBench) HUD.Toast("Nothing to fix on this one: no stain, no damage.", HUD.Info);
        else if (slot.Cloth.NeedsRepair) HUD.Toast("Fix it at the Fix Bench first.", HUD.Warn);
    }

    public override void WorkHold(PlayerController player, float dt)
    {
        if (!WantsWork(player)) return;
        playerWorkedAt = Time.time;
        if (IsPack && player != null && RefillJob) { AddRefill(dt); return; }
        AddProgress(dt);
    }

    /// <summary>A hired helper works here when the player is not.</summary>
    public void AssistWork(float dt)
    {
        if (!HasWork || Time.time - playerWorkedAt < 0.2f) return;
        AddProgress(dt);
    }

    private void AddProgress(float dt)
    {
        lastWorkAt = Time.time;
        bool returning = ReturnJob;
        slot.Progress += dt / JobDuration;
        if (slot.Progress < 1f) return;
        slot.Progress = 0f;
        var cloth = slot.Cloth;
        var pos = slot.Anchor.position;
        bool newBag = NeedsNewBag(cloth);
        if (returning)
        {
            if (newBag) UseBag();
            cloth.BagForReturn();
            Fx.Burst(pos, cloth.IsBroken ? HUD.Bad : HUD.Warn, 8, 2f);
            if (ToBagRack(cloth)) return;
            if (cloth.MultiOrder) { RackFullToast(cloth); return; }
            HUD.Toast(cloth.IsBroken
                ? $"Ruined {cloth.DisplayName} bagged. Take it to the Pickup counter: its customer will be paid ${OrderManager.ReturnCharge(cloth)}."
                : $"{cloth.DisplayName} bagged to go back unfinished. Take it to the Pickup counter (refund ${OrderManager.ReturnCharge(cloth)}).", HUD.Warn);
            return;
        }
        if (IsFixBench && cloth.NeedsRepair && !cloth.NextFixIsStain)
        {
            var what = ClothBase.DefectName(cloth.CurrentDefect).ToLower();
            if (cloth.Repair())
            {
                if (GameManager.Instance != null) GameManager.Instance.Repairs++;
                Fx.Burst(pos, new Color(0.8f, 0.6f, 1f), 12, 2.4f);
                // more to fix: the next tool comes out (keep holding E)
                string still = cloth.NeedsRepair ? $"it is still {cloth.DefectList}"
                             : cloth.IsStained ? "the stain is next" : null;
                FloatingText.Spawn(pos + Vector3.up * 0.7f, still != null ? "FIXED! NEXT..." : "REPAIRED!", HUD.Good, 1.3f);
                HUD.Toast(still != null ? $"Fixed the {what} {cloth.DisplayName}. Keep holding: {still}."
                                        : $"Fixed the {what} {cloth.DisplayName}. It continues where it was.", HUD.Good);
            }
            return;
        }
        if (cloth.TryProcess(step))
        {
            if (IsPack && cloth.IsFinished && newBag) UseBag();
            Fx.Burst(pos, HUD.Good, 8, 2f);
            if (step == ProcessStep.StainRemoval)
                HUD.Toast(cloth.NeedsRepair ? $"Stain removed! Keep holding: it is still {cloth.DefectList}." : "Stain removed!", HUD.Good);
            else if (cloth.IsFinished && !ToBagRack(cloth))
            {
                if (cloth.MultiOrder) RackFullToast(cloth);
                else HUD.Toast($"{cloth.DisplayName} is packed! Deliver it at the Pickup counter.", HUD.Good);
            }
        }
    }

    private static void RackFullToast(ClothBase cloth)
        => HUD.Toast($"Order #{cloth.Order.Id}: packed, but the Bag Hooks is full. The bag waits here - hang it on a free hook.", HUD.Warn);

    /// <summary>Pack station: a cloth of an order of several goes into its order's bag on the Bag Hooks.</summary>
    private bool ToBagRack(ClothBase cloth)
    {
        if (!IsPack || !cloth.MultiOrder || BagRackStation.Instance == null || !BagRackStation.Instance.CanTake(cloth)) return false;
        Take(slot);
        return BagRackStation.Instance.Collect(cloth);
    }

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        bool work = WantsWork(null);
        if (Scrubbing && slot.Cloth != null) slot.Cloth.SetStainFade(Mathf.Clamp01((slot.Progress - SprayShare) / (1f - SprayShare)));
        if (Mending) slot.Cloth.SetFixProgress(Tool == FixTool.Stain ? 0f : slot.Progress);
        slot.Bar.Show(work && slot.Progress > 0f);
        bool returning = work && ReturnJob;
        slot.Bar.SetValue(slot.Progress, Mending ? new Color(0.8f, 0.6f, 1f)
            : returning ? (slot.Cloth.IsBroken ? HUD.Bad : new Color(1f, 0.6f, 0.2f)) : new Color(1f, 0.8f, 0.3f));
        bool packWaiting = IsPack && !slot.IsEmpty && slot.Cloth != null && !slot.Cloth.ReturnBagged && !slot.Cloth.IsFinished;
        // a packed bag of an order of several waiting here because the rack is full
        bool rackFull = IsPack && !slot.IsEmpty && BagRackStation.IsPackedMulti(slot.Cloth) && RackFull(slot.Cloth);
        bool noBags = packWaiting && NoBagFor(slot.Cloth);
        UpdateBagCounter();
        if (IsPack && RefillJob && !rackFull)
        {
            // low on bags and nothing to pack: hold E to open a new pack (the bar shows it)
            bool refilling = Time.time - playerWorkedAt < 0.15f || refillProgress > 0f;
            slot.Bar.Show(refilling);
            slot.Bar.SetValue(refillProgress, new Color(0.45f, 0.8f, 0.55f));
            string cost = $"${GameData.Balance.bagPackCost}";
            hint.SetText(noBags ? $"No bags! Hold E: {cost}" : $"Hold E: new bags {cost}");
            hint.SetColor(noBags ? new Color(1f, 0.45f, 0.4f) : new Color(0.7f, 1f, 0.75f));
            UpdateFold();
            return;
        }
        bool hangNow = IsPack && !rackFull && !slot.IsEmpty && BagRackStation.IsPackedMulti(slot.Cloth);
        hint.SetText(rackFull ? "Hooks full: hang it later" : hangNow ? "Hang it on the Bag Hooks" : noBags ? "Out of bags!" : !work ? "" : !returning ? ToolHint(Tool) : slot.Cloth.IsBroken ? "Hold E: bag (ruined)" : "Hold E: bag as return");
        hint.SetColor(noBags || rackFull ? new Color(1f, 0.45f, 0.4f) : hangNow ? new Color(0.7f, 1f, 0.75f) : returning ? new Color(1f, 0.75f, 0.5f) : Color.white);
        if (step == ProcessStep.Fold && job == Job.Step) UpdateFold();
        if (IsFixBench)
        {
            UpdateScrub();
            UpdateMend();
            UpdateTools();
        }
    }

    /// <summary>
    /// Fix Bench, a defect: while E is held the needle leaves the pin cushion and sews across the cloth, one stitch
    /// after another (it bobs up and down through the cloth). Letting go puts it back; the stitches stay.
    /// When the repair is done the stitches go with the defect mark and the needle goes home.
    /// </summary>
    private void UpdateMend()
    {
        if (needle == null)
        {
            needle = new GameObject("Needle").AddComponent<SpriteRenderer>();
            needle.transform.SetParent(transform, false);
            needle.transform.localPosition = NeedleRest;
            needle.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
            needle.sprite = PixelArt.Get("needle");
            needle.sortingOrder = 10;
            needleShadow = AddToolShadow(needle);
            for (int i = 0; i < StitchCount; i++)
            {
                var st = new GameObject("Stitch" + i).AddComponent<SpriteRenderer>();
                st.transform.SetParent(slot.Anchor, false);
                st.transform.localPosition = StitchPos(i);
                st.transform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 12f : -12f); // a little zigzag
                st.sprite = PixelArt.Get("stitch");
                st.sortingOrder = 9;
                st.enabled = false;
                stitches.Add(st);
            }
        }

        bool work = WantsWork(null) && Tool == FixTool.Sew;
        int shown = work ? Mathf.FloorToInt(slot.Progress * StitchCount) : 0;
        for (int i = 0; i < stitches.Count; i++) stitches[i].enabled = i < shown;

        bool sewing = work && Time.time - lastWorkAt < 0.15f;
        needle.enabled = needleShadow.enabled = sewing;
        Vector2 pos = needle.transform.localPosition;
        if (sewing)
        {
            // at the next stitch, going in and out of the cloth
            var at = (Vector2)slot.Anchor.localPosition + StitchPos(Mathf.Min(shown, StitchCount - 1)) + new Vector2(0.03f, 0.12f);
            at.y += Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.07f;
            needle.transform.localPosition = Vector2.MoveTowards(pos, at, Time.deltaTime * 6f);
            needle.transform.localRotation = Quaternion.Euler(0f, 0f, -10f);
        }
        else
        {
            needle.transform.localPosition = Vector2.MoveTowards(pos, NeedleRest, Time.deltaTime * 4f);
            needle.transform.localRotation = Quaternion.RotateTowards(needle.transform.localRotation, Quaternion.Euler(0f, 0f, -25f), Time.deltaTime * 200f);
        }
    }

    /// <summary>Stitches run across the middle of the cloth, left to right.</summary>
    private static Vector2 StitchPos(int i) => new Vector2(-0.21f + i * 0.07f, -0.02f);

    /// <summary>
    /// Fix Bench, a stain: while E is held the brush leaves its spot and scrubs the stain in small circles, foam
    /// builds up around it and the stain fades (team stain sheets). When the stain is gone the foam pops.
    /// Letting go puts the brush back; the foam and the half-faded stain stay.
    /// </summary>
    private void UpdateScrub()
    {
        if (brush == null)
        {
            brush = new GameObject("Brush").AddComponent<SpriteRenderer>();
            brush.transform.SetParent(transform, false);
            brush.transform.localPosition = BrushRest;
            brush.transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            brush.sprite = PixelArt.Get("brush");
            brush.transform.localScale = Vector3.one * 0.7f; // leaves the stain and the foam in view
            brush.sortingOrder = 10;
            brushShadow = AddToolShadow(brush);
            var rng = new System.Random(3);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 0.05f + 0.17f * (float)rng.NextDouble();
                var f = new GameObject("Foam" + i).AddComponent<SpriteRenderer>();
                f.transform.SetParent(slot.Anchor, false);
                f.transform.localPosition = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f);
                f.sprite = PixelArt.Get(i % 3 == 0 ? "foam_l" : "foam_s");
                f.sortingOrder = 9;
                f.enabled = false;
                foam.Add(f);
            }
        }

        bool work = WantsWork(null) && Scrubbing;
        float scrub = work ? Mathf.Clamp01((slot.Progress - SprayShare) / (1f - SprayShare)) : 0f;
        bool scrubbing = work && slot.Progress >= SprayShare && Time.time - lastWorkAt < 0.15f;
        brush.enabled = brushShadow.enabled = scrubbing;
        Vector2 pos = brush.transform.localPosition;
        if (scrubbing)
        {
            // small fast circles on the stain (the cloth centre), the brush tilting with the stroke
            float t = Time.time * 13f;
            var target = (Vector2)slot.Anchor.localPosition + new Vector2(Mathf.Cos(t) * 0.09f, Mathf.Sin(t) * 0.05f - 0.02f);
            brush.transform.localPosition = Vector2.MoveTowards(pos, target, Time.deltaTime * 8f);
            brush.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t) * 12f);
        }
        else
        {
            brush.transform.localPosition = Vector2.MoveTowards(pos, BrushRest, Time.deltaTime * 4f);
            brush.transform.localRotation = Quaternion.RotateTowards(brush.transform.localRotation, Quaternion.Euler(0f, 0f, 8f), Time.deltaTime * 200f);
        }

        // foam grows with the progress; when the stain is gone it pops
        int shown = work ? Mathf.CeilToInt(scrub * foam.Count) : 0;
        for (int i = 0; i < foam.Count; i++)
        {
            foam[i].enabled = i < shown;
            if (i < shown) foam[i].transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 4f + i));
        }
        if (hadFoam && shown == 0 && !slot.IsEmpty && !work)
            Fx.Burst(slot.Anchor.position, new Color(0.85f, 0.95f, 1f), 10, 2f); // stain gone: the foam pops
        hadFoam = shown > 0;
    }

    // ---------------- Fix Bench: the other tools ----------------

    /// <summary>A tool lying on the Fix Bench: it goes to the cloth while it is used and back to its spot after.</summary>
    private class BenchTool
    {
        public SpriteRenderer R;
        public SpriteRenderer Shadow;
        public Vector2 Rest;
        public float RestRot;
        public bool Standing;   // stands on the table (a bottle) or lies flat (the sponge)
        public float FootY;     // standing: from its middle down to its foot (station units)
        public Vector3 ShadowScale;
        public float Lift;      // 0 on the table .. 1 picked up and in use
    }

    private BenchTool sprayTool, spongeTool, steamerTool, dyeTool;
    private float fxTimer;

    private BenchTool MakeTool(string name, string sprite, Vector2 rest, float restRot, float scale, bool standing)
    {
        var r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.transform.localScale = Vector3.one * scale;
        r.transform.localPosition = rest;
        r.transform.localRotation = Quaternion.Euler(0f, 0f, restRot);
        r.sprite = PixelArt.Get(sprite);
        r.sortingOrder = 10;
        var t = new BenchTool { R = r, Rest = rest, RestRot = restRot, Standing = standing };
        // the shadow is the station's child (not the tool's): it stays on the table when the tool is lifted
        var sh = new GameObject(name + "Shadow").AddComponent<SpriteRenderer>();
        sh.transform.SetParent(transform, false);
        sh.sortingOrder = 9;
        var size = (Vector2)r.sprite.bounds.size * scale;
        if (standing)
        {
            // a flat little oval at its foot, cast to the right (the light comes from the top left)
            sh.sprite = PixelArt.Get("tool_shadow");
            float w = size.x * 1.05f;
            t.ShadowScale = new Vector3(w / 0.5f, w * 0.42f / 0.1875f, 1f);
            t.FootY = -size.y * 0.5f + 0.02f;
        }
        else
        {
            // lying flat: its own outline, a pixel down and right (like the clothes on a table)
            sh.sprite = r.sprite;
            t.ShadowScale = Vector3.one * scale;
        }
        sh.transform.localScale = t.ShadowScale;
        t.Shadow = sh;
        UpdateToolShadow(t);
        return t;
    }

    /// <summary>The tool's shadow under it: on the table it hugs the tool; lifted, it stays down on the table,
    /// further off and fainter.</summary>
    private static void UpdateToolShadow(BenchTool t)
    {
        var tr = t.R.transform;
        var sh = t.Shadow.transform;
        float k = t.Lift;
        if (t.Standing)
        {
            sh.localPosition = (Vector2)tr.localPosition + new Vector2(0.05f + 0.1f * k, t.FootY - 0.02f - 0.16f * k);
            sh.localRotation = Quaternion.identity;
            sh.localScale = t.ShadowScale * (1f - 0.3f * k);
            t.Shadow.color = new Color(0.18f, 0.08f, 0.22f, 0.45f * (1f - 0.45f * k));
        }
        else
        {
            sh.localPosition = (Vector2)tr.localPosition + new Vector2(1f, -1f) / 16f * (1f + 2.5f * k);
            sh.localRotation = tr.localRotation;
            t.Shadow.color = new Color(0.18f, 0.08f, 0.22f, 0.42f * (1f - 0.45f * k));
        }
    }

    /// <summary>A tight shadow of the tool's own outline, a pixel down and right (light from the top left, like
    /// the clothes lying on a surface). It moves with the tool.</summary>
    private static SpriteRenderer AddToolShadow(SpriteRenderer tool)
    {
        var sh = new GameObject("Shadow").AddComponent<SpriteRenderer>();
        sh.transform.SetParent(tool.transform, false);
        float s = Mathf.Max(0.01f, tool.transform.localScale.x);
        sh.transform.localPosition = new Vector2(1f, -1f) / 16f / s;
        sh.sprite = tool.sprite;
        sh.color = new Color(0.18f, 0.08f, 0.22f, 0.42f);
        sh.sortingOrder = tool.sortingOrder - 1;
        return sh;
    }

    /// <summary>In use: towards 'target' (station space) tilted 'rot'; otherwise back to its spot.</summary>
    private static void MoveTool(BenchTool t, bool active, Vector2 target, float rot)
    {
        var tr = t.R.transform;
        Vector2 to = active ? target : t.Rest;
        float speed = active ? 7f : 4f;
        tr.localPosition = Vector2.MoveTowards(tr.localPosition, to, Time.deltaTime * speed);
        tr.localRotation = Quaternion.RotateTowards(tr.localRotation, Quaternion.Euler(0f, 0f, active ? rot : t.RestRot), Time.deltaTime * 300f);
        // lifted while it is away from its spot, set down when it is back
        bool away = active || Vector2.Distance(tr.localPosition, t.Rest) > 0.02f;
        t.R.enabled = t.Shadow.enabled = away;
        t.Lift = Mathf.MoveTowards(t.Lift, away ? 1f : 0f, Time.deltaTime * 5f);
        UpdateToolShadow(t);
    }

    /// <summary>
    /// The Fix Bench tools other than the brush and the needle, each with its own little job while E is held:
    /// the detergent spray tilts over a stain and sprays it (the first part of a stain job, then the brush scrubs);
    /// the sponge wipes mold off in quick strokes; the steamer hovers over a wrinkled / shrunk cloth puffing steam
    /// (the cloth stretches back); the dye bottle drips colour onto a faded cloth.
    /// </summary>
    private void UpdateTools()
    {
        if (sprayTool == null)
        {
            // two columns beside the mat, spaced out: left needle (pin cushion) / steamer / sponge,
            // right spray / dye; the brush lies on the front of the table
            sprayTool = MakeTool("Spray", "spray_bottle", new Vector2(0.69f, 0.28f), 0f, 0.8f, true);
            spongeTool = MakeTool("Sponge", "sponge", new Vector2(-0.72f, -0.5f), 0f, 0.8f, false);
            steamerTool = MakeTool("Steamer", "steamer", new Vector2(-0.72f, -0.04f), 0f, 0.68f, true);
            dyeTool = MakeTool("Dye", "dye_bottle", new Vector2(0.7f, -0.42f), 0f, 0.8f, true);
        }
        var tool = WantsWork(null) ? Tool : FixTool.None;
        bool using_ = tool != FixTool.None && Time.time - lastWorkAt < 0.15f;
        Vector2 c = slot.Anchor.localPosition;
        Vector3 cw = slot.Anchor.position;
        float t = Time.time;
        fxTimer -= Time.deltaTime;
        bool fxNow = false;
        if (using_ && fxTimer <= 0f) { fxNow = true; fxTimer = 0.16f; }

        bool spraying = using_ && tool == FixTool.Stain && slot.Progress < SprayShare;
        MoveTool(sprayTool, spraying, c + new Vector2(0.34f, 0.26f), 30f);
        if (spraying && fxNow && Vector2.Distance(sprayTool.R.transform.localPosition, c + new Vector2(0.34f, 0.26f)) < 0.05f)
        {
            var nozzle = sprayTool.R.transform.TransformPoint(new Vector3(-0.22f, 0.31f, 0f));
            Fx.Spray(nozzle, (Vector2)cw + Random.insideUnitCircle * 0.1f);
        }

        bool wiping = using_ && tool == FixTool.Mold;
        MoveTool(spongeTool, wiping, c + new Vector2(Mathf.Sin(t * 11f) * 0.17f, Mathf.Sin(t * 5.5f) * 0.07f), Mathf.Sin(t * 11f) * 10f);
        if (wiping && fxNow) Fx.Burst(cw + (Vector3)Random.insideUnitCircle * 0.15f, new Color(0.85f, 1f, 0.85f), 3, 0.9f);

        bool steaming = using_ && tool == FixTool.Steam;
        MoveTool(steamerTool, steaming, c + new Vector2(Mathf.Sin(t * 2.6f) * 0.2f, 0.3f), 0f);
        if (steaming && fxNow) Fx.Steam(steamerTool.R.transform.position + new Vector3(0f, -0.25f, 0f), 2);

        bool dyeing = using_ && tool == FixTool.Dye;
        MoveTool(dyeTool, dyeing, c + new Vector2(0.22f + Mathf.Sin(t * 3f) * 0.05f, 0.3f), 150f);
        if (dyeing && fxNow)
            Fx.Burst(cw + (Vector3)Random.insideUnitCircle * 0.18f, new Color(0.95f, 0.4f, 0.6f), 3, 0.7f);
    }

    /// <summary>
    /// Pack station, a finished cloth: while E is held the cloth is folded for real (FoldView): left side over, right side over,
    /// bottom half up. The progress stays when E is let go, so the cloth stays half folded. Each finished fold
    /// gives a little pop; when done the cloth turns into its tied-up package.
    /// </summary>
    private void UpdateFold()
    {
        if (foldView == null) foldView = FoldView.Create(slot.Anchor);
        var cloth = slot.IsEmpty ? null : slot.Cloth;
        float progress = cloth != null && WantsWork(null) ? slot.Progress : 0f;
        bool returning = progress > 0f && ReturnJob;
        // a return is only bagged; a finished cloth is folded first, then bagged
        float p = returning ? 0f : Mathf.Clamp01(progress / FoldShare);
        float bagQ = returning ? progress : progress <= FoldShare ? 0f : (progress - FoldShare) / (1f - FoldShare);
        // The bag artwork is wider than the unfolded garment. Fit it into the same work area.
        if (ThirdPartyArt.Enabled && cloth != null)
        {
            float wrapped = cloth.IsFinished || cloth.ReturnBagged ? 1f : Mathf.Clamp01(bagQ * 4f);
            float size = Mathf.Lerp(PackClothSize, ClothBase.Size, wrapped);
            if (!Mathf.Approximately(cloth.transform.localScale.x, size))
            {
                float badge = ClothBase.Size / size;
                cloth.transform.localScale = new Vector3(size, size * 0.61f, 1f);
                cloth.SetBadgeTransform(Quaternion.identity, new Vector3(badge, badge / 0.61f, 1f));
            }
        }
        UpdateBagging(cloth, bagQ, returning ? (cloth.IsBroken ? "bag_ruined" : "bag_unfinished") : "bag_done");
        if (cloth == null || p <= 0f)
        {
            foldView.Hide();
            if (cloth != null && foldHid) cloth.SetHidden(false);
            foldHid = false;
            foldStage = 0;
            return;
        }
        if (!foldHid) { cloth.SetHidden(true); foldHid = true; } // the fold view draws it now

        int stage = Mathf.Min(FoldView.Folds, (int)(p * FoldView.Folds));
        if (stage > foldStage)
        {
            // a fold is done: a little pop and puff
            foldPop = 1f;
            Fx.Burst(slot.Anchor.position, new Color(1f, 0.97f, 0.88f), 5, 1.4f);
            AudioManager.Play(AudioManager.Sfx.Fold, 0.4f, 1f, 0.1f);
        }
        foldStage = stage;
        foldPop = Mathf.Max(0f, foldPop - Time.deltaTime * 5f);
        foldView.Show(cloth, p, 5, 1f + 0.1f * Mathf.Sin(foldPop * Mathf.PI));
    }

    /// <summary>
    /// Pack station, the bag going on (q: 0 - 1). First the plastic film is pulled up over the cloth from the bottom
    /// (its rim moves up, the tie at the neck shows last), then the neck is twisted shut with a little wobble. When it
    /// is done the cloth's own bag takes over, drawn the same, so nothing jumps.
    /// </summary>
    private void UpdateBagging(ClothBase cloth, float q, string bagKey)
    {
        if (bagRoot == null)
        {
            bagRoot = new GameObject("BagAnim").transform;
            bagRoot.SetParent(slot.Anchor, false);
            bagFilm = new GameObject("Film").AddComponent<SpriteRenderer>();
            bagFilm.transform.SetParent(bagRoot, false);
            bagFilm.sortingOrder = 9;
            bagFilm.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            bagMask = new GameObject("Mask").AddComponent<SpriteMask>();
            bagMask.transform.SetParent(bagRoot, false);
            bagMask.sprite = PixelArt.Get("white");
            bagMask.isCustomRangeActive = true;
            bagMask.backSortingOrder = 8;
            bagMask.frontSortingOrder = 9;
            bagRim = new GameObject("Rim").AddComponent<SpriteRenderer>();
            bagRim.transform.SetParent(bagRoot, false);
            bagRim.sprite = PixelArt.Get("white");
            bagRim.sortingOrder = 10;
        }
        bool on = cloth != null && q > 0f;
        var now = on ? cloth : null;
        if (bagCloth != now)
        {
            if (bagCloth != null) bagCloth.SetBagging(false); // taken off half bagged: as it was
            bagCloth = now;
            if (now != null) now.SetBagging(true);
        }
        bagFilm.enabled = bagMask.enabled = on;
        if (!on)
        {
            bagRim.enabled = false;
            bagRoot.localRotation = Quaternion.identity;
            bagTied = false;
            return;
        }
        bagRoot.localPosition = cloth.transform.localPosition;
        bagFilm.sprite = PixelArt.Get(bagKey);

        // 1. pull the film up over the cloth
        const float pullShare = 0.7f;
        float r = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(q / pullShare));
        float bottom = -BagH * 0.5f, top = bottom + BagH * r;
        bagMask.transform.localPosition = new Vector2(0f, (bottom - 0.1f + top) * 0.5f);
        bagMask.transform.localScale = new Vector3(BagW + 0.2f, top - bottom + 0.1f, 1f);
        bagRim.enabled = r < 0.98f;
        bagRim.transform.localPosition = new Vector2(0f, top);
        bagRim.transform.localScale = new Vector3(BagW * (0.9f + 0.1f * r), 1.5f / 16f, 1f);
        bagRim.color = bagKey == "bag_done" ? new Color32(70, 150, 85, 230)
            : bagKey == "bag_ruined" ? new Color32(190, 70, 70, 230) : new Color32(200, 160, 40, 230);

        // 2. twist the neck shut: a squeeze and a wobble that settles
        float t = Mathf.Clamp01((q - pullShare) / (1f - pullShare));
        if (t > 0f && !bagTied)
        {
            bagTied = true;
            AudioManager.Play(AudioManager.Sfx.Fold, 0.4f, 1f, 0.1f);
            Fx.Burst(slot.Anchor.position + Vector3.up * 0.35f, new Color(1f, 0.97f, 0.88f), 4, 1.2f);
        }
        if (t <= 0f) bagTied = false;
        float wobble = Mathf.Sin(t * Mathf.PI * 3f) * 8f * (1f - t);
        bagRoot.localRotation = Quaternion.Euler(0f, 0f, wobble);
        float squeeze = 1f - 0.08f * Mathf.Sin(t * Mathf.PI);
        var cs = cloth.transform.localScale;
        bagRoot.localScale = new Vector3(cs.x * squeeze, cs.y * (1f + 0.04f * Mathf.Sin(t * Mathf.PI)), 1f);
    }
}
