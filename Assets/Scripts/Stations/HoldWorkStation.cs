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

    public override bool KidCanReach => true;
    public ProcessStep Step => step;
    public bool IsRepairBench => job == Job.Repair;
    protected override bool AcceptsDefective => job == Job.Repair;

    public void Init(ProcessStep workStep, float workDuration)
    {
        step = workStep;
        duration = workDuration;
        slot = AddSlot(new Vector2(0f, 0.05f), new Vector2(0f, 0.85f));
        hint = WorldText.Create(transform, new Vector2(0f, 1.12f), "", 0.24f, Color.white, 31);
    }

    public void InitRepair(float workDuration)
    {
        job = Job.Repair;
        Init(ProcessStep.Fold, workDuration);
    }

    private bool HasValidCloth => !slot.IsEmpty && slot.Cloth != null && !slot.Cloth.IsBroken;

    public bool HasWork => WantsWork(null);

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
            else if (cloth.IsFinished) HUD.Toast($"{cloth.DisplayName} is packed! Deliver it at the front counter.", HUD.Good);
        }
    }

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        bool work = WantsWork(null);
        slot.Bar.Show(work && slot.Progress > 0f);
        slot.Bar.SetValue(slot.Progress, job == Job.Repair ? new Color(0.8f, 0.6f, 1f) : new Color(1f, 0.8f, 0.3f));
        hint.SetText(work ? "Hold E / Mouse" : "");
    }
}
