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
/// Can be upgraded (upgrade kit / shop) to 2x speed. Random event: the machine jams - hold E to fix it.
/// </summary>
public class MachineStation : Station
{
    protected override bool ClothLiesFlat => false; // hanging / in the water / inside the machine

    [SerializeField] private MachineKind kind;
    [SerializeField] private float duration = 8f;
    [SerializeField] private float overdueLimit = 20f;
    [SerializeField] private float speedMultiplier = 1f;
    [SerializeField] private float fixTime = 2.5f;

    public MachineKind Kind => kind;
    public bool IsUpgraded => speedMultiplier > 1f;
    public bool IsJammed { get; private set; }
    public float Duration => duration;
    public bool HasFinishedCloth => slot != null && !slot.IsEmpty && slot.Done && slot.Cloth != null && !slot.Cloth.IsBroken;
    public bool IsRunning => slot != null && !slot.IsEmpty && !slot.Done;
    public override bool Animating => IsRunning && !IsJammed;
    public ClothBase ClothInside => slot != null && !slot.IsEmpty ? slot.Cloth : null;

    private Slot slot;
    private WorldText upgradeMark;
    private WorldText statusText;
    private Vector3 basePos;
    private float fixProgress;
    private float smokeTimer;
    private WorldBar fixBar;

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
        fixBar = WorldBar.Create(transform, new Vector2(0f, 0.95f), 1.1f);
        fixBar.Show(false);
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
            var icon = PixelArt.Get(PixelArt.ClothKey(c.Type));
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

    /// <summary>Random event: stops the machine until the player fixes it.</summary>
    public bool Jam()
    {
        if (IsJammed) return false;
        IsJammed = true;
        fixProgress = 0f;
        Fx.Smoke(transform.position + Vector3.up * 0.4f, 8);
        AudioManager.Play(AudioManager.Sfx.Ruined, 0.6f, 1f);
        FloatingText.Spawn(transform.position + Vector3.up * 0.9f, "JAMMED!", HUD.Bad);
        return true;
    }

    public override bool WantsWork(PlayerController player) => IsJammed;

    public override void WorkHold(PlayerController player, float dt)
    {
        if (!IsJammed) return;
        fixProgress += dt / fixTime;
        if (Random.value < dt * 6f) FloatingText.Spawn(transform.position + (Vector3)Random.insideUnitCircle * 0.4f, "clank!", HUD.Info, 0.5f);
        if (fixProgress >= 1f)
        {
            IsJammed = false;
            fixBar.Show(false);
            Fx.Burst(transform.position, HUD.Good, 10, 2f);
            HUD.Toast($"{title} fixed!", HUD.Good);
            AudioManager.Play(AudioManager.Sfx.MachineStart, 0.6f, 1.5f);
        }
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

        if (IsJammed)
        {
            HUD.Toast($"The {title} is jammed! Hold E (or the mouse) to fix it.", HUD.Bad);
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
                player.Hold(outgoing);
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
        if (!HasFinishedCloth || IsJammed) return null;
        return Take(slot) as ClothBase;
    }

    protected override void OnPlaced(Slot s)
    {
        AudioManager.Play(AudioManager.Sfx.MachineStart, 0.6f, 1.5f);
        // the cloth itself is not drawn inside the machine; the drum window shows it (UpdateDrum)
        if (s.Cloth != null) s.Cloth.SetHidden(true);
    }

    protected override void OnTaken(Slot s)
    {
        statusText.SetText("");
        transform.localPosition = basePos;
    }

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        UpdateDrum();

        if (IsJammed)
        {
            transform.localPosition = basePos;
            statusText.SetText(Mathf.Repeat(Time.time, 0.6f) < 0.4f ? "JAMMED - hold E" : "");
            statusText.SetColor(HUD.Bad);
            slot.Bar.Show(false);
            fixBar.Show(true);
            fixBar.SetValue(fixProgress, new Color(1f, 0.7f, 0.3f));
            smokeTimer -= Time.deltaTime;
            if (smokeTimer <= 0f)
            {
                smokeTimer = 0.5f;
                Fx.Smoke(transform.position + Vector3.up * 0.5f, 1);
            }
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
            slot.Progress += Time.deltaTime * speedMultiplier / duration;
            slot.Bar.Show(true);
            slot.Bar.SetValue(slot.Progress, new Color(0.3f, 0.7f, 1f));
            // shake while running
            transform.localPosition = basePos + (Vector3)(Random.insideUnitCircle * 0.03f);
            statusText.SetText("");

            if (slot.Progress >= 1f)
            {
                slot.Done = true;
                transform.localPosition = basePos;
                ApplyStep(cloth);
                if (cloth != null && !cloth.IsBroken) AudioManager.Play(AudioManager.Sfx.MachineDone, 0.7f, 2.5f);
            }
            return;
        }

        // Done: waiting to be taken out
        if (cloth == null || cloth.IsBroken)
        {
            slot.Bar.Show(false);
            statusText.SetText(cloth != null ? "RUINED" : "");
            statusText.SetColor(HUD.Bad);
            return;
        }

        if (cloth.NeedsRepair)
        {
            slot.Bar.Show(false);
            statusText.SetText("DAMAGED");
            statusText.SetColor(HUD.Warn);
            return;
        }

        slot.Overdue += Time.deltaTime;
        float left = overdueLimit - slot.Overdue;
        slot.Bar.Show(true);
        slot.Bar.SetValue(left / overdueLimit, left < 7f ? HUD.Bad : HUD.Good);
        bool blink = left < 7f && Mathf.Repeat(Time.time, 0.5f) < 0.25f;
        statusText.SetText(blink ? "" : "DONE!");
        statusText.SetColor(left < 7f ? HUD.Bad : HUD.Good);

        if (left <= 0f)
        {
            slot.Overdue = 0f;
            cloth.AddDefect(kind == MachineKind.Washer ? Defect.Moldy : Defect.Overheated, OverdueReason(cloth));
        }
    }

    private void ApplyStep(ClothBase cloth)
    {
        if (cloth == null || cloth.IsBroken) return;
        switch (kind)
        {
            case MachineKind.Washer: cloth.Wash(WashMethod.MachineWash, null); break;
            case MachineKind.DryCleaner: cloth.Wash(WashMethod.DryClean, null); break;
            case MachineKind.Dryer: cloth.Dry(DryMethod.MachineDry, null); break;
        }
        if (!cloth.IsBroken && !cloth.NeedsRepair)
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
