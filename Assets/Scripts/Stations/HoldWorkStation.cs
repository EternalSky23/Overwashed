using UnityEngine;

/// <summary>
/// Stain remover / Pack station / repair bench: place a cloth, then HOLD E / left mouse until the bar fills.
/// The Pack station is where EVERY cloth leaves the workshop: a finished one is folded and put in a green bag;
/// a ruined one, or one the player gives up on, is only bagged (quicker: returnBagTime) in a red / yellow return
/// bag, and its customer is paid compensation at the Pickup counter.
/// A hired helper (Folder) can also work here, more slowly (see Assistant); it never decides to give one back.
/// </summary>
public class HoldWorkStation : Station
{
    public enum Job { Step, Repair }

    [SerializeField] private ProcessStep step = ProcessStep.StainRemoval;
    [SerializeField] private float duration = 2f;
    [SerializeField] private Job job = Job.Step;
    private Slot slot;
    private WorldText hint;
    private float playerWorkedAt = -10f;
    private static readonly Vector2 SlotBase = new Vector2(0f, 0.05f);
    private int foldStage;
    private float foldPop;
    private FoldView foldView;

    // stain remover: a brush scrubs the stain, foam builds up, the stain fades
    private SpriteRenderer brush;
    private readonly System.Collections.Generic.List<SpriteRenderer> foam = new System.Collections.Generic.List<SpriteRenderer>();
    private static readonly Vector2 BrushRest = new Vector2(-0.4f, 0.4f); // on the table, behind the cloth
    private float lastWorkAt = -10f;
    private bool hadFoam;

    // repair bench: a needle sews a line of stitches across the cloth
    private SpriteRenderer needle;
    private readonly System.Collections.Generic.List<SpriteRenderer> stitches = new System.Collections.Generic.List<SpriteRenderer>();
    private static readonly Vector2 NeedleRest = new Vector2(-0.5f, 0.4f); // in the pin cushion
    private const int StitchCount = 7;
    private bool foldHid;

    public override bool KidCanReach => true;
    protected override float ClothSquash => 0.78f; // lying flat on the mat, like on a table
    public ProcessStep Step => step;
    public bool IsRepairBench => job == Job.Repair;
    protected override bool AcceptsDefective => job == Job.Repair || IsPack;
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
    private float JobDuration => ReturnJob ? GameData.Balance.returnBagTime : duration + (IsPack ? GameData.Balance.returnBagTime : 0f);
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
        slot = AddSlot(SlotBase, new Vector2(0f, 0.85f));
        hint = WorldText.Create(transform, new Vector2(0f, 1.12f), "", 0.24f, Color.white, 31);
    }

    public void InitRepair(float workDuration)
    {
        job = Job.Repair;
        Init(ProcessStep.Fold, workDuration);
    }

    private bool HasValidCloth => !slot.IsEmpty && slot.Cloth != null && (IsPack || !slot.Cloth.IsBroken);

    /// <summary>Work a helper may do: not bagging an unfinished cloth (giving it back is the player's call).</summary>
    public bool HasWork => WantsWork(null) && (!ReturnJob || slot.Cloth.IsBroken || slot.Progress > 0f);
    /// <summary>Progress of the current job (0 - 1).</summary>
    public float WorkProgress => slot != null ? slot.Progress : 0f;

    public override bool WantsWork(PlayerController player)
    {
        if (!HasValidCloth) return false;
        var c = slot.Cloth;
        if (job == Job.Repair) return c.NeedsRepair;
        if (IsPack)
        {
            if (c.ReturnBagged || c.AwaitingPickup) return false;
            if (c.IsBroken || c.NeedsRepair) return true; // bag it to go back
            return !c.IsFinished && c.Order != null && !c.Order.Closed;
        }
        if (c.NeedsRepair) return false;
        if (step == ProcessStep.StainRemoval) return c.IsStained;
        return !c.IsFinished;
    }

    public override void WorkPress(PlayerController player)
    {
        if (WantsWork(player))
        {
            if (ReturnJob && !slot.Cloth.IsBroken && slot.Progress <= 0f && player != null)
                HUD.Toast($"Not finished: bagging the {slot.Cloth.DisplayName} to give it back as it is. Its customer gets a ${OrderManager.ReturnCharge(slot.Cloth)} refund. Let go to stop.", HUD.Warn);
            AudioManager.Play(step == ProcessStep.StainRemoval ? AudioManager.Sfx.Stain : AudioManager.Sfx.Fold, 0.7f, 1f, 0.05f);
            // stain remover: a puff of spray from the bottle onto the stain first
            if (step == ProcessStep.StainRemoval && job == Job.Step)
                Fx.Burst(slot.Anchor.position + new Vector3(0.12f, 0.12f, 0f), new Color(0.75f, 0.9f, 1f), 6, 1.2f);
            return;
        }
        if (!HasValidCloth) return;
        if (IsPack && slot.Cloth.ReturnBagged) { HUD.Toast("Already bagged - take it to the Pickup counter.", HUD.Info); return; }
        if (job == Job.Repair) HUD.Toast("Nothing to repair on this one.", HUD.Info);
        else if (slot.Cloth.NeedsRepair) HUD.Toast("Repair it at the Repair Bench first.", HUD.Warn);
        else if (step == ProcessStep.StainRemoval && !slot.Cloth.IsStained) HUD.Toast("There is no stain on this one.", HUD.Info);
    }

    public override void WorkHold(PlayerController player, float dt)
    {
        if (!WantsWork(player)) return;
        playerWorkedAt = Time.time;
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
        if (returning)
        {
            cloth.BagForReturn();
            Fx.Burst(pos, cloth.IsBroken ? HUD.Bad : HUD.Warn, 8, 2f);
            HUD.Toast(cloth.IsBroken
                ? $"Ruined {cloth.DisplayName} bagged. Take it to the Pickup counter: its customer will be paid ${OrderManager.ReturnCharge(cloth)}."
                : $"{cloth.DisplayName} bagged to go back unfinished. Take it to the Pickup counter (refund ${OrderManager.ReturnCharge(cloth)}).", HUD.Warn);
            return;
        }
        if (job == Job.Repair)
        {
            var what = ClothBase.DefectName(cloth.CurrentDefect).ToLower();
            if (cloth.Repair())
            {
                if (GameManager.Instance != null) GameManager.Instance.Repairs++;
                Fx.Burst(pos, new Color(0.8f, 0.6f, 1f), 12, 2.4f);
                FloatingText.Spawn(pos + Vector3.up * 0.7f, "REPAIRED!", HUD.Good, 1.3f);
                HUD.Toast($"Fixed the {what} {cloth.DisplayName}. It continues where it was.", HUD.Good);
            }
            return;
        }
        if (cloth.TryProcess(step))
        {
            Fx.Burst(pos, HUD.Good, 8, 2f);
            if (step == ProcessStep.StainRemoval) HUD.Toast("Stain removed!", HUD.Good);
            else if (cloth.IsFinished) HUD.Toast($"{cloth.DisplayName} is packed! Deliver it at the Pickup counter.", HUD.Good);
        }
    }

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        bool work = WantsWork(null);
        if (step == ProcessStep.StainRemoval && job == Job.Step && slot.Cloth != null) slot.Cloth.SetStainFade(slot.Progress);
        slot.Bar.Show(work && slot.Progress > 0f);
        bool returning = work && ReturnJob;
        slot.Bar.SetValue(slot.Progress, job == Job.Repair ? new Color(0.8f, 0.6f, 1f)
            : returning ? (slot.Cloth.IsBroken ? HUD.Bad : new Color(1f, 0.6f, 0.2f)) : new Color(1f, 0.8f, 0.3f));
        hint.SetText(!work ? "" : !returning ? "Hold E / Mouse" : slot.Cloth.IsBroken ? "Hold E: bag (ruined)" : "Hold E: bag as return");
        hint.SetColor(returning ? new Color(1f, 0.75f, 0.5f) : Color.white);
        if (step == ProcessStep.Fold && job == Job.Step) UpdateFold();
        if (step == ProcessStep.StainRemoval && job == Job.Step) UpdateScrub();
        if (job == Job.Repair) UpdateMend();
    }

    /// <summary>
    /// Repair bench: while E is held the needle leaves the pin cushion and sews across the cloth, one stitch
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

        bool work = WantsWork(null);
        int shown = work ? Mathf.FloorToInt(slot.Progress * StitchCount) : 0;
        for (int i = 0; i < stitches.Count; i++) stitches[i].enabled = i < shown;

        bool sewing = work && Time.time - lastWorkAt < 0.15f;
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
    /// Stain remover: while E is held the brush leaves its spot and scrubs the stain in small circles, foam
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

        bool work = WantsWork(null);
        bool scrubbing = work && Time.time - lastWorkAt < 0.15f;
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
        int shown = work ? Mathf.CeilToInt(slot.Progress * foam.Count) : 0;
        for (int i = 0; i < foam.Count; i++)
        {
            foam[i].enabled = i < shown;
            if (i < shown) foam[i].transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 4f + i));
        }
        if (hadFoam && shown == 0 && !slot.IsEmpty && !work)
            Fx.Burst(slot.Anchor.position, new Color(0.85f, 0.95f, 1f), 10, 2f); // stain gone: the foam pops
        hadFoam = shown > 0;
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
        foldView.Show(cloth, p, 5, 1f + 0.1f * Mathf.Sin(foldPop * Mathf.PI), ClothSquash);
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
