using UnityEngine;

/// <summary>
/// Stain remover / folding table / repair bench: place a cloth, then HOLD E / left mouse until the bar fills.
/// A hired helper (Folder) can also work here, more slowly (see Assistant).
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
    public ProcessStep Step => step;
    public bool IsRepairBench => job == Job.Repair;
    protected override bool AcceptsDefective => job == Job.Repair;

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

    private bool HasValidCloth => !slot.IsEmpty && slot.Cloth != null && !slot.Cloth.IsBroken;

    public bool HasWork => WantsWork(null);
    /// <summary>Progress of the current job (0 - 1).</summary>
    public float WorkProgress => slot != null ? slot.Progress : 0f;

    public override bool WantsWork(PlayerController player)
    {
        if (!HasValidCloth) return false;
        var c = slot.Cloth;
        if (job == Job.Repair) return c.NeedsRepair;
        if (c.NeedsRepair) return false;
        if (step == ProcessStep.StainRemoval) return c.IsStained;
        return !c.IsFinished;
    }

    public override void WorkPress(PlayerController player)
    {
        if (WantsWork(player))
        {
            AudioManager.Play(step == ProcessStep.StainRemoval ? AudioManager.Sfx.Stain : AudioManager.Sfx.Fold, 0.7f, 1f, 0.05f);
            // stain remover: a puff of spray from the bottle onto the stain first
            if (step == ProcessStep.StainRemoval && job == Job.Step)
                Fx.Burst(slot.Anchor.position + new Vector3(0.12f, 0.12f, 0f), new Color(0.75f, 0.9f, 1f), 6, 1.2f);
            return;
        }
        if (!HasValidCloth) return;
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
        if (!WantsWork(null) || Time.time - playerWorkedAt < 0.2f) return;
        AddProgress(dt);
    }

    private void AddProgress(float dt)
    {
        lastWorkAt = Time.time;
        slot.Progress += dt / duration;
        if (slot.Progress < 1f) return;
        slot.Progress = 0f;
        var cloth = slot.Cloth;
        var pos = slot.Anchor.position;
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
        slot.Bar.SetValue(slot.Progress, job == Job.Repair ? new Color(0.8f, 0.6f, 1f) : new Color(1f, 0.8f, 0.3f));
        hint.SetText(work ? "Hold E / Mouse" : "");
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
    /// Fold &amp; Pack: while E is held the cloth is folded for real (FoldView): left side over, right side over,
    /// bottom half up. The progress stays when E is let go, so the cloth stays half folded. Each finished fold
    /// gives a little pop; when done the cloth turns into its tied-up package.
    /// </summary>
    private void UpdateFold()
    {
        if (foldView == null) foldView = FoldView.Create(slot.Anchor);
        var cloth = slot.IsEmpty ? null : slot.Cloth;
        float p = cloth != null && WantsWork(null) ? slot.Progress : 0f;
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
}
