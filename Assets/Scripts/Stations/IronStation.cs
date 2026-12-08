using UnityEngine;

/// <summary>
/// Ironing board: HOLD E / left mouse, release when the bar is inside the green zone.
/// Feedback (TA): success shows a big "PERFECT!", sparkles, steam and a pop; too early shows "TOO EARLY";
/// holding too long burns the cloth (defect, -1 star) with smoke.
/// </summary>
public class IronStation : Station
{
    [SerializeField] private float fillTime = 2.2f;
    [SerializeField] private float zoneMin = 0.62f;
    [SerializeField] private float zoneMax = 0.85f;
    private Slot slot;
    private WorldText hint;
    private bool holding;
    private float steamTimer;
    private float flashTimer;

    public override bool KidCanReach => true;

    public void Init(float fill, float min, float max)
    {
        fillTime = fill;
        zoneMin = min;
        zoneMax = max;
        slot = AddSlot(new Vector2(-0.15f, 0.05f), new Vector2(0f, 0.8f), 1.4f);
        slot.Bar.SetZone(zoneMin, zoneMax);
        hint = WorldText.Create(transform, new Vector2(0f, 1.05f), "", 0.24f, Color.white, 31);
    }

    private bool HasValidCloth => !slot.IsEmpty && slot.Cloth != null && !slot.Cloth.IsBroken && !slot.Cloth.NeedsRepair;

    public override bool WantsWork(PlayerController player) => HasValidCloth && !slot.Cloth.IsFinished;

    public override void WorkPress(PlayerController player)
    {
        if (!WantsWork(player)) return;
        holding = true;
        AudioManager.Play(AudioManager.Sfx.Iron, 0.5f, 1.5f, 0.05f);
        slot.Progress = 0f;
    }

    public override void WorkHold(PlayerController player, float dt)
    {
        if (!holding || !WantsWork(player)) return;
        slot.Progress += dt / fillTime;
        steamTimer -= dt;
        if (steamTimer <= 0f)
        {
            steamTimer = 0.18f;
            Fx.Steam(slot.Anchor.position + Vector3.up * 0.2f, 1);
        }
        if (slot.Progress >= 1f)
        {
            holding = false;
            slot.Progress = 0f;
            var cloth = slot.Cloth;
            Fx.Smoke(slot.Anchor.position, 8);
            FloatingText.Spawn(slot.Anchor.position + Vector3.up * 0.7f, "BURNT!", HUD.Bad, 1.4f);
            cloth.AddDefect(Defect.Burnt, $"{cloth.DisplayName} burnt by the iron!");
        }
    }

    public override void WorkRelease(PlayerController player)
    {
        if (!holding) return;
        holding = false;
        float p = slot.Progress;
        slot.Progress = 0f;
        if (!HasValidCloth) return;

        var pos = slot.Anchor.position;
        if (p >= zoneMin && p <= zoneMax)
        {
            var cloth = slot.Cloth;
            if (cloth.TryProcess(ProcessStep.Iron))
            {
                // make success impossible to miss
                FloatingText.Spawn(pos + Vector3.up * 0.75f, "PERFECT!", HUD.Good, 1.6f);
                Fx.Burst(pos, new Color(0.5f, 1f, 0.55f), 16, 3f);
                Fx.Steam(pos + Vector3.up * 0.2f, 6);
                Pop.On(transform, 0.12f);
                flashTimer = 0.6f;
                AudioManager.Play(AudioManager.Sfx.Deliver, 0.6f, 1f);
                HUD.Toast($"{cloth.DisplayName} ironed perfectly!  Next: {Next(cloth)}", HUD.Good);
            }
        }
        else if (p > 0.08f)
        {
            FloatingText.Spawn(pos + Vector3.up * 0.7f, "TOO EARLY", HUD.Warn, 1f);
            HUD.Toast("Not pressed enough - hold until the bar reaches the green zone!", HUD.Warn);
        }
    }

    private static string Next(ClothBase c)
    {
        var n = c.NextStep;
        return n.HasValue ? ProcessStepUtil.ShortName(n.Value) : "deliver";
    }

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        bool work = WantsWork(null);
        slot.Bar.Show(work || flashTimer > 0f);
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            slot.Bar.SetValue(1f, Mathf.Repeat(Time.time, 0.2f) < 0.1f ? HUD.Good : Color.white);
            hint.SetText("IRONED!");
            hint.SetColor(HUD.Good);
            return;
        }
        bool inZone = slot.Progress >= zoneMin && slot.Progress <= zoneMax;
        slot.Bar.SetValue(slot.Progress, slot.Progress > zoneMax ? HUD.Bad : inZone ? HUD.Good : new Color(1f, 0.85f, 0.35f));
        hint.SetText(!work ? "" : holding ? (inZone ? "RELEASE NOW!" : slot.Progress > zoneMax ? "TOO HOT!" : "keep holding...") : "Hold E, release in green");
        hint.SetColor(inZone && holding ? HUD.Good : slot.Progress > zoneMax ? HUD.Bad : Color.white);
        if (!work) holding = false;
    }
}
