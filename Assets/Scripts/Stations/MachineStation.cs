using UnityEngine;

public enum MachineKind
{
    Washer,
    Dryer,
    DryCleaner,
}

/// <summary>
/// Washer / dryer / dry cleaner. Put a cloth in and it starts automatically.
/// When finished, take the cloth out soon: every <see cref="overdueLimit"/> seconds it stays inside
/// it gets a defect (moldy / overheated, -1 star).
/// Holding a cloth at a finished machine swaps the two (take the done one out, put the new one in).
/// Can be upgraded (upgrade kit / shop) to 2x speed.
/// </summary>
public class MachineStation : Station
{
    protected override bool ClothLiesFlat => false; // hanging / in the water / inside the machine

    [SerializeField] private MachineKind kind;
    [SerializeField] private float duration = 8f;
    [SerializeField] private float overdueLimit = 20f;
    private bool warning;
    private float beepIn;

    /// <summary>A finished cloth has been waiting so long that the overdue hit is near (flashing and beeping).</summary>
    public bool IsWarning => warning;
    /// <summary>The warning flash is in its bright half right now.</summary>
    public bool FlashOn { get; private set; }
    [SerializeField] private float speedMultiplier = 1f;

    public MachineKind Kind => kind;
    public bool IsUpgraded => speedMultiplier > 1f;
    public float Duration => duration;
    public bool HasFinishedCloth => slot != null && !slot.IsEmpty && slot.Done && slot.Cloth != null && !slot.Cloth.IsBroken;
    public bool IsRunning => slot != null && !slot.IsEmpty && !slot.Done;
    /// <summary>How far the current run is (0 - 1).</summary>
    public float RunProgress => slot != null ? slot.Progress : 0f;
    public override bool Animating => IsRunning && !Halted;
    /// <summary>A power cut in its room: it stands still (a running wash pauses, a finished cloth stops counting
    /// towards mold / smoke) until the power is back.</summary>
    public bool NoPower => PowerCut.Out && Room == Room.Back;
    /// <summary>Stands still: no power, or time stands still (focus time).</summary>
    public bool Halted => NoPower || FocusTime.Active;
    public ClothBase ClothInside => slot != null && !slot.IsEmpty ? slot.Cloth : null;

    private Slot slot;
    private WorldText upgradeMark;
    private WorldText statusText;
    private Vector3 basePos;

    // the cloth seen through the drum window (team machine art only); it tumbles while the machine runs
    private SpriteRenderer drumCloth;
    private Vector2 drumCenter;
    private float drumRadius;
    private float drumAngle;
    private Sprite[] blob;
    private ClothBase blobFor;

    public void Init(MachineKind machineKind, float machineDuration, float overdue)
    {
        kind = machineKind;
        duration = machineDuration;
        overdueLimit = overdue;
        slot = AddSlot(new Vector2(0f, -0.1f), new Vector2(0f, 0.95f));
        upgradeMark = WorldText.Create(transform, new Vector2(0.62f, 0.55f), "", 0.3f, new Color(1f, 0.85f, 0.1f), 31);
        statusText = WorldText.Create(transform, new Vector2(0f, 1.3f), "", 0.26f, Color.white, 31);
        basePos = transform.localPosition;

        if (ThirdPartyArt.TryGetDrum(SpriteKey, out drumCenter, out drumRadius, out var glass))
        {
            drumCloth = new GameObject("DrumCloth").AddComponent<SpriteRenderer>();
            drumCloth.transform.SetParent(transform, false);
            drumCloth.sortingOrder = 2;
            drumCloth.enabled = false;
            var g = new GameObject("DrumGlass").AddComponent<SpriteRenderer>();
            g.transform.SetParent(transform, false);
            g.sprite = glass;
            g.sortingOrder = 3;
        }
    }

    /// <summary>Show the cloth inside the drum: still when the machine is idle or done, tumbling while it runs.</summary>
    private void UpdateDrum()
    {
        if (drumCloth == null) return;
        var c = ClothInside;
        drumCloth.enabled = c != null;
        if (c == null) { drumAngle = 0f; return; }
        if (blobFor != c)
        {
            // one crumpled bundle in the cloth's own colour (the same look as the original sheet)
            blobFor = c;
            var icon = PixelArt.Get(c.ArtKey);
            blob = ThirdPartyArt.LaundryBlob(ThirdPartyArt.MainColor(icon), ThirdPartyArt.SheetPpu(SpriteKey));
            if (blob == null) blob = new[] { icon };
        }
        drumCloth.color = c.IsBroken ? new Color(0.55f, 0.55f, 0.55f) : Color.white;
        if (Animating) drumAngle += Time.deltaTime * (kind == MachineKind.Washer ? 260f : 170f);
        // tumbling: it rides around the drum, rolls over and changes shape every quarter turn;
        // when the machine stops it lies at the bottom of the drum
        float a = drumAngle * Mathf.Deg2Rad;
        drumCloth.sprite = blob[Mathf.FloorToInt(drumAngle / 90f) % blob.Length];
        drumCloth.transform.localScale = Vector3.one;
        drumCloth.transform.localPosition = drumCenter + new Vector2(-Mathf.Sin(a), -Mathf.Cos(a)) * drumRadius * 0.32f;
        drumCloth.transform.localRotation = Quaternion.Euler(0f, 0f, -drumAngle * 0.5f);
    }

    public void Upgrade()
    {
        if (IsUpgraded) return;
        speedMultiplier = 2f;
        upgradeMark.SetText("x2");
        AudioManager.Play(AudioManager.Sfx.Upgrade);
        var bolt = new GameObject("UpgradeBolt").AddComponent<SpriteRenderer>();
        bolt.sprite = PixelArt.Get("bolt");
        bolt.sortingOrder = 31;
        bolt.transform.SetParent(transform, false);
        bolt.transform.localPosition = new Vector3(0.3f, 0.55f, 0f);
        Fx.Burst(transform.position, new Color(1f, 0.9f, 0.3f), 16, 3f);
        FloatingText.Spawn(transform.position + Vector3.up, "UPGRADED!", HUD.Good);
    }

    public override void Interact(PlayerController player)
    {
        if (player.Held is UpgradeKit kit)
        {
            if (IsUpgraded)
            {
                HUD.Toast($"The {title} is already upgraded.", HUD.Warn);
                return;
            }
            player.Release();
            Destroy(kit.gameObject);
            Upgrade();
            HUD.Toast($"{title} upgraded! 2x speed", HUD.Good);
            return;
        }

        if (player.IsHolding && smokeLeft > 0f)
        {
            HUD.Toast($"The {title} is still smoking - usable again in {Mathf.CeilToInt(smokeLeft)}s.", HUD.Warn);
            return;
        }
        if (player.IsHolding && slot.Done && kind != MachineKind.Washer && overdueHits >= 1)
        {
            HUD.Toast($"The {title} is smoking: take the cloth out with empty hands first.", HUD.Warn);
            return;
        }

        if (player.IsHolding)
        {
            var why = Rejection(player.Held);
            if (why != null)
            {
                HUD.Toast(why, HUD.Warn);
                return;
            }
            if (slot.IsEmpty)
            {
                Place(player.Release(), slot);
                return;
            }
            if (slot.Done)
            {
                // swap: take the finished cloth out, put the new one in
                var incoming = player.Release();
                var outgoing = Take(slot);
                Place(incoming, slot);
                player.HoldSwap(outgoing);
                return;
            }
            HUD.Toast($"The {title} is busy.", HUD.Warn);
            return;
        }

        if (!slot.IsEmpty)
        {
            if (!slot.Done) HUD.Toast($"Stopped the {title} early.", HUD.Warn);
            player.Hold(Take(slot));
        }
    }

    /// <summary>NPC (runner): take the finished cloth out.</summary>
    public ClothBase NpcTakeFinished()
    {
        if (!HasFinishedCloth || IsBlocked) return null;
        return Take(slot) as ClothBase;
    }

    protected override void OnPlaced(Slot s)
    {
        overdueHits = 0;
        AudioManager.Play(AudioManager.Sfx.MachineStart, 0.6f, 1.5f);
        // the cloth itself is not drawn inside the machine; the drum window shows it (UpdateDrum)
        if (s.Cloth != null) s.Cloth.SetHidden(true);
    }

    protected override void OnTaken(Slot s)
    {
        // a dryer / dry cleaner that was smoking goes on smoking for a while after the cloth is out
        if (kind != MachineKind.Washer && overdueHits >= 1 && !IsBurning) smokeLeft = GameData.Balance.smokeCoolTime;
        overdueHits = 0;
        warning = false;
        SetAlert(0f);
        statusText.SetText("");
        transform.localPosition = basePos;
    }

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        // closing time: the machines go quiet (no overclock beeps, ejects or overdue alarms over the result screen)
        if (GameManager.Instance != null && !GameManager.Instance.IsRunning) return;
        UpdateDrum();
        TickOverclock();

        if (IsBlocked)
        {
            // on fire / cooling down: StationFire shows it; the machine is dead meanwhile
            warning = false;
            smokeLeft = 0f; // the fire took over
            slot.Bar.Show(false);
            statusText.SetText("");
            return;
        }

        if (smokeLeft > 0f && slot.IsEmpty)
        {
            // still smoking with nothing inside: it cools down by itself, the bar fills up as it does
            if (!FocusTime.Active) smokeLeft -= Time.deltaTime;
            overdueSmokeIn -= Time.deltaTime;
            if (overdueSmokeIn <= 0f)
            {
                overdueSmokeIn = 0.35f;
                Fx.Smoke(transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 0.6f, 0f), 1);
            }
            transform.localPosition = basePos;
            slot.Bar.Show(true);
            slot.Bar.SetValue(1f - smokeLeft / GameData.Balance.smokeCoolTime, new Color(0.62f, 0.62f, 0.66f));
            statusText.SetText("SMOKING");
            statusText.SetColor(new Color(0.8f, 0.8f, 0.85f));
            if (smokeLeft <= 0f)
            {
                smokeLeft = 0f;
                slot.Bar.Show(false);
                statusText.SetText("");
                FloatingText.Spawn(transform.position + Vector3.up * 0.9f, "READY", HUD.Good, 0.9f);
            }
            return;
        }

        // the warning only lasts while a finished cloth waits inside (set again below while it does)
        if (warning) { warning = false; SetAlert(0f); }

        if (Halted)
        {
            transform.localPosition = basePos;
            if (!slot.IsEmpty && !slot.Done) { slot.Bar.Show(true); slot.Bar.SetValue(slot.Progress, new Color(0.45f, 0.5f, 0.6f)); }
            else slot.Bar.Show(false);
            statusText.SetText(!NoPower || slot.IsEmpty || Mathf.Repeat(Time.time, 1f) < 0.35f ? "" : "NO POWER");
            statusText.SetColor(new Color(0.75f, 0.8f, 0.95f));
            return;
        }

        if (slot.IsEmpty)
        {
            transform.localPosition = basePos;
            statusText.SetText("");
            return;
        }

        var cloth = slot.Cloth;
        if (!slot.Done)
        {
            slot.Progress += Time.deltaTime * speedMultiplier * (Overclocked ? GameData.Balance.overclockSpeed : 1f) / duration;
            slot.Bar.Show(true);
            slot.Bar.SetValue(slot.Progress, new Color(0.3f, 0.7f, 1f));
            // shake while running (wildly when overclocked)
            transform.localPosition = basePos + (Vector3)(Random.insideUnitCircle * (Overclocked ? 0.07f : 0.03f));
            statusText.SetText("");

            if (slot.Progress >= 1f)
            {
                slot.Done = true;
                transform.localPosition = basePos;
                ApplyStep(cloth);
                if (cloth != null && !cloth.IsBroken) AudioManager.Play(AudioManager.Sfx.MachineDone, 0.7f, 2.5f);
                if (Overclocked && cloth != null) Eject(cloth);
            }
            return;
        }

        // Done: waiting to be taken out. Left too long it gets worse: the first hit (machineOverdue) makes the cloth in
        // a washer moldy / a dryer smoke (-1 star), the second (overdueSecondHit) more mold / sets a dryer on fire.
        var B = GameData.Balance;
        if (cloth != null) slot.Overdue += Time.deltaTime;
        TickOverflow();

        float next = overdueHits == 0 ? overdueLimit : overdueHits == 1 ? B.overdueSecondHit : -1f;
        float prev = overdueHits == 0 ? 0f : overdueLimit;
        bool canHit = next > 0f && cloth != null && !cloth.IsBroken;
        float left = canHit ? next - slot.Overdue : 0f;
        float warn = Mathf.Min(B.machineWarnTime, next - prev);
        warning = canHit && left < warn;

        if (cloth == null || cloth.IsBroken)
        {
            SetAlert(0f);
            slot.Bar.Show(false);
            statusText.SetText(cloth != null ? "RUINED" : "");
            statusText.SetColor(HUD.Bad);
            return;
        }

        float k = warning ? Mathf.Clamp01(1f - left / warn) : 0f; // 0 -> 1 over the warning
        // the bar counts down to the next hit: green (orange once damaged), then orange -> red in the warning
        slot.Bar.Show(canHit);
        if (canHit) slot.Bar.SetValue(left / (next - prev), warning ? Color.Lerp(new Color(1f, 0.6f, 0.15f), HUD.Bad, k) : cloth.NeedsRepair ? HUD.Warn : HUD.Good);
        if (warning)
        {
            // the machine flashes orange, faster and faster, and beeps (faster in the last 3 s; quieter from the
            // other room)
            float freq = Mathf.Lerp(2f, 6f, k);
            bool on = Mathf.Repeat(Time.time * freq, 1f) < 0.5f;
            FlashOn = on;
            SetAlert(on ? 0.85f : 0.15f);
            beepIn -= Time.deltaTime;
            if (beepIn <= 0f)
            {
                beepIn = left < 3f ? 0.35f : 1f;
                bool here = PlayerController.All.Count == 0 || PlayerController.AnyIn(Room);
                AudioManager.Play(AudioManager.Sfx.Beep, here ? 0.6f : 0.25f);
            }
            statusText.SetText(on ? "TAKE IT OUT!" : "");
            statusText.SetColor(HUD.Bad);
        }
        else
        {
            SetAlert(0f);
            beepIn = 0f;
            statusText.SetText(cloth.NeedsRepair ? "DAMAGED" : "DONE!");
            statusText.SetColor(cloth.NeedsRepair ? HUD.Warn : HUD.Good);
        }

        if (canHit && left <= 0f)
        {
            warning = false;
            SetAlert(0f);
            overdueHits++;
            OverdueHit(cloth, overdueHits);
        }
    }

    // ---------------- overclock (random event) ----------------

    private float overclockLeft, warmLeft, sparkIn;
    private int lastWarnBeep;
    private WorldText overclockText;

    /// <summary>Running at overclockSpeed x speed; every finished cloth is shot out of the door.</summary>
    public bool Overclocked => overclockLeft > 0f && warmLeft <= 0f;
    /// <summary>Winding up: the warning before the overclock starts.</summary>
    public bool OverclockCharging => warmLeft > 0f;
    /// <summary>Winding up or overclocked.</summary>
    public bool OverclockActive => overclockLeft > 0f;
    public float OverclockLeft => overclockLeft;

    /// <summary>The warning first (overclockWarn seconds: shaking, beeping, "OVERCLOCK IN 3"), then the overclock.</summary>
    public void StartOverclock()
    {
        overclockLeft = GameData.Balance.overclockTime;
        warmLeft = GameData.Balance.overclockWarn;
        lastWarnBeep = -1;
        if (overclockText == null)
            overclockText = WorldText.Create(transform, new Vector2(0f, 1.62f), "", 0.28f, new Color(1f, 0.6f, 0.15f), 55);
        FloatingText.Spawn(transform.position + Vector3.up * 1.6f, "WINDING UP...", new Color(1f, 0.75f, 0.3f), 1.1f);
        if (warmLeft <= 0f) BeginOverclock();
    }

    private void BeginOverclock()
    {
        warmLeft = 0f;
        HUD.Banner("OVERCLOCK!", new Color(1f, 0.6f, 0.15f));
        if (overclockText == null)
            overclockText = WorldText.Create(transform, new Vector2(0f, 1.62f), "", 0.28f, new Color(1f, 0.6f, 0.15f), 55);
        Fx.Burst(transform.position + Vector3.up * 0.3f, new Color(1f, 0.85f, 0.2f), 20, 3.4f);
        FloatingText.Spawn(transform.position + Vector3.up * 1.6f, "OVERCLOCK!", new Color(1f, 0.6f, 0.15f), 1.4f);
        AudioManager.Play(AudioManager.Sfx.Upgrade, 0.9f, 1.3f);
    }

    /// <summary>Counts down (paused while the machine is halted) and throws sparks.</summary>
    private void TickOverclock()
    {
        if (overclockLeft <= 0f) return;
        if (warmLeft > 0f)
        {
            // the warning: a whine getting faster, a few sparks, the countdown over the machine
            if (!Halted && !IsBlocked) warmLeft -= Time.deltaTime;
            int sec = Mathf.CeilToInt(warmLeft);
            if (sec != lastWarnBeep && warmLeft > 0f)
            {
                lastWarnBeep = sec;
                AudioManager.Play(AudioManager.Sfx.Beep, 0.6f, 1f + (GameData.Balance.overclockWarn - sec) * 0.25f);
            }
            if (!IsRunning) transform.localPosition = basePos + (Vector3)(Random.insideUnitCircle * 0.02f);
            sparkIn -= Time.deltaTime;
            if (sparkIn <= 0f && !Halted)
            {
                sparkIn = 0.35f;
                Fx.Burst(transform.position + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.2f, 0.6f), 0f), new Color(1f, 0.85f, 0.3f), 1, 1.4f);
            }
            if (overclockText != null) overclockText.SetText(Mathf.Repeat(Time.time * 3f, 1f) < 0.65f ? $"OVERCLOCK IN {Mathf.Max(1, sec)}" : "");
            if (warmLeft <= 0f) BeginOverclock();
            return;
        }
        if (!Halted && !IsBlocked) overclockLeft -= Time.deltaTime;
        sparkIn -= Time.deltaTime;
        if (sparkIn <= 0f && !Halted)
        {
            sparkIn = 0.15f;
            Fx.Burst(transform.position + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.1f, 0.7f), 0f),
                new Color(1f, Random.Range(0.6f, 0.95f), 0.2f), 2, 2f);
        }
        // about to shoot a cloth out: shout it, so the players can run to the door
        bool incoming = !slot.IsEmpty && !slot.Done && slot.Progress > 0.6f;
        if (overclockText != null)
            overclockText.SetText(overclockLeft <= 0f ? "" : incoming ? (Mathf.Repeat(Time.time * 6f, 1f) < 0.6f ? "INCOMING!" : "")
                : Mathf.Repeat(Time.time * 4f, 1f) < 0.7f ? $"OVERCLOCK {Mathf.CeilToInt(overclockLeft)}" : "");
        if (overclockLeft <= 0f)
        {
            overclockLeft = 0f;
            if (overclockText != null) overclockText.SetText("");
            FloatingText.Spawn(transform.position + Vector3.up * 1.2f, "back to normal", new Color(0.8f, 0.85f, 0.9f), 0.9f);
        }
    }

    /// <summary>Overclock: the finished cloth bursts out of the door. A player with free hands standing at the door
    /// catches it; otherwise it flies across the workshop and lands on the floor.</summary>
    private void Eject(ClothBase cloth)
    {
        Take(slot);
        Vector2 door = (Vector2)transform.position + new Vector2(0f, -0.7f);
        PlayerController catcher = null;
        float best = GameData.Balance.overclockCatch;
        foreach (var p in PlayerController.All)
        {
            if (p == null || !p.CanTakeCloth) continue; // free hands, or room on the double-deck basket
            float d = Vector2.Distance(p.transform.position, door);
            if (d <= best) { best = d; catcher = p; }
        }
        Fx.Burst(door, new Color(1f, 0.85f, 0.3f), 10, 2.6f);
        if (catcher != null)
        {
            catcher.TakeCloth(cloth);
            FloatingText.Spawn(catcher.transform.position + Vector3.up * 1.1f, "CATCH!", HUD.Good, 1.1f);
            return;
        }
        var land = FloorCloth.LandingSpot(door, 1.5f, 9f);
        FloorCloth.Launch(cloth, door, land);
        FloatingText.Spawn(door + Vector2.up * 0.4f, "WHOOSH!", new Color(1f, 0.6f, 0.15f), 0.9f);
    }

    private int overdueHits;
    private float overdueSmokeIn;
    private float smokeLeft;

    /// <summary>Smoking with nothing inside (after its overheated cloth was taken out): seconds until it has cooled.</summary>
    public float SmokeLeft => smokeLeft;
    public bool Smoking => smokeLeft > 0f;
    protected override bool PlaceBlocked => smokeLeft > 0f;

    /// <summary>How many times the cloth inside has been hit for waiting too long (0, 1, 2).</summary>
    public int OverdueHits => overdueHits;
    /// <summary>The next overdue hit sets this machine on fire (a dryer / dry cleaner that already smokes).</summary>
    public bool NextHitIsFire => kind != MachineKind.Washer && overdueHits == 1;
    private void OverdueHit(ClothBase cloth, int hit)
    {
        if (kind == MachineKind.Washer)
        {
            // left wet in the drum: it goes moldy (-1 star each hit, no fire: a washer is full of water)
            cloth.AddDefect(Defect.Moldy, hit == 1 ? $"{cloth.DisplayName} left wet in the washer - it smells moldy!"
                                                   : $"{cloth.DisplayName} is still in the washer - even more mold!");
            Fx.Burst(transform.position + Vector3.up * 0.3f, new Color(0.55f, 0.7f, 0.45f), 10, 1.6f);
            AudioManager.Play(AudioManager.Sfx.Ruined, 0.6f, 1.5f);
            if (hit == 1) HUD.Toast($"The {title} sat too long: the {cloth.DisplayName} went moldy! Take it out.", HUD.Bad);
            return;
        }
        if (hit == 1)
        {
            cloth.AddDefect(Defect.Overheated, OverdueReason(cloth));
            Fx.Smoke(transform.position + Vector3.up * 0.5f, 8);
            HUD.Toast($"The {title} is smoking! Take the cloth out before it catches fire!", HUD.Bad);
            return;
        }
        Ignite($"The {title} caught fire! Grab the extinguisher on the left wall and hold E at the fire!");
    }

    /// <summary>A dryer / dry cleaner that already smokes keeps smoking until the cloth is out.</summary>
    private void TickOverflow()
    {
        if (overdueHits == 0 || slot.IsEmpty || kind == MachineKind.Washer) return;
        overdueSmokeIn -= Time.deltaTime;
        if (overdueSmokeIn <= 0f)
        {
            overdueSmokeIn = 0.35f;
            Fx.Smoke(transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 0.6f, 0f), 1);
        }
    }

    public override bool CanBurn => true;

    protected override void OnIgnited()
    {
        warning = false;
        FlashOn = false;
        SetAlert(0f);
        slot.Bar.Show(false);
        statusText.SetText("");
        transform.localPosition = basePos;
    }

    /// <summary>Tests / screenshots: finish the cycle now and pretend the cloth has waited <paramref name="overdue"/> s.</summary>
    public void DebugSkip(float overdue)
    {
        if (slot == null || slot.IsEmpty) return;
        if (!slot.Done) slot.Progress = 1f;
        slot.Overdue = overdue;
        // hits already "behind" this time are skipped (no effect), the next one is still to come
        overdueHits = overdue >= GameData.Balance.overdueSecondHit ? 2 : overdue >= overdueLimit ? 1 : 0;
    }

    protected override bool CanBasketTake(Slot itemSlot) => itemSlot.Done;

    private void ApplyStep(ClothBase cloth)
    {
        if (cloth == null || cloth.IsBroken) return;
        int previousStep = cloth.StepIndex;
        switch (kind)
        {
            case MachineKind.Washer: cloth.Wash(WashMethod.MachineWash, null); break;
            case MachineKind.DryCleaner: cloth.Wash(WashMethod.DryClean, null); break;
            case MachineKind.Dryer: cloth.Dry(DryMethod.MachineDry, null); break;
        }
        // a step that was not done (nano detergent kept a wrong one from counting) does not finish the cloth;
        // overclocked: it shoots out at once instead
        if (cloth.StepIndex > previousStep && !cloth.IsBroken && !cloth.NeedsRepair && !Overclocked)
        {
            HUD.Toast($"{cloth.DisplayName} is done in the {title}! Take it out soon.", HUD.Info);
        }
    }

    private string OverdueReason(ClothBase cloth)
    {
        switch (kind)
        {
            case MachineKind.Dryer: return $"{cloth.DisplayName} overheated in the dryer!";
            case MachineKind.DryCleaner: return $"{cloth.DisplayName} left too long in the dry cleaner!";
            default: return $"{cloth.DisplayName} left wet in the washer - it smells moldy!";
        }
    }
}
