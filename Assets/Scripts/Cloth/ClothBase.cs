using System;
using System.Collections.Generic;
using UnityEngine;

public enum ClothState
{
    Broken = -1,
    NotHandled,
    Washed,
    Dried,
    Finished,
}

public enum ClothType
{
    TShirt,
    Shirt,
    Sweater,
    Suit,
}

/// <summary>What went wrong with a cloth. A defective cloth must be fixed at the Repair Bench first.</summary>
public enum Defect
{
    None,
    Shrunk,     // wrong washer / dryer
    Faded,      // wrong dry clean
    Wrinkled,   // wrong rack / folded too early
    Burnt,      // iron held too long / ironed when it should not
    Moldy,      // left wet in a finished washer
    Overheated, // left in a finished dryer / dry cleaner
    SetStain,   // washed while still stained
}

/// <summary>
/// Base class of every cloth. Each cloth type defines an ordered procedure (state machine) in its ClothData.
///
/// Quality: every cloth starts with 3 stars. A mistake (wrong step, machine not emptied, burnt by the iron,
/// washed with a stain...) does NOT throw the cloth away any more: it costs one star and gives the cloth a
/// <see cref="Defect"/>, which has to be fixed at the Repair Bench before it can continue. Losing the last
/// star ruins it. Fewer stars = less money on delivery.
/// A stained cloth must go through StainRemoval before anything else.
/// </summary>
public abstract class ClothBase : MonoBehaviour, IHoldable
{
    public const int MaxStars = 3;

    [SerializeField]
    private ClothState clothState = ClothState.NotHandled;
    [SerializeField]
    protected int profit = 0;
    [SerializeField]
    protected int compensate = 0;
    [SerializeField]
    protected int scoreGain = 0;

    [SerializeField]
    private bool isStained = false;
    [SerializeField]
    private int stepIndex = 0;
    [SerializeField]
    private int stars = MaxStars;
    [SerializeField]
    private Defect defect = Defect.None;

    public bool IsBroken => clothState < 0;
    public bool IsFinished => clothState == ClothState.Finished;
    public bool IsStained => isStained;
    public ClothState State => clothState;
    public int Profit => profit;
    public int Compensate => compensate;
    public int ScoreGain => scoreGain;
    public int Stars => stars;
    public Defect CurrentDefect => defect;
    public bool NeedsRepair => defect != Defect.None && !IsBroken;
    public string BrokenReason { get; private set; } = "";
    public string DefectReason { get; private set; } = "";

    /// <summary>The order this cloth belongs to (set by OrderManager).</summary>
    public Order Order { get; set; }

    /// <summary>The station the cloth is currently placed on (null when held by the player).</summary>
    public Station CurrentStation { get; set; }

    public event Action<ClothBase> OnBroken;
    public event Action<ClothBase> OnDefect;
    public event Action<ClothBase> OnChanged;

    // ---- defined by every cloth type ----
    public abstract ClothType Type { get; }
    public ClothData Data => GameData.Cloth(Type);
    public virtual string DisplayName => Data.displayName;
    private ProcessStep[] procedureCache;
    /// <summary>Correct procedure, without the optional stain removal step.</summary>
    protected ProcessStep[] Procedure => procedureCache ??= Data.procedure.ToArray();
    public virtual bool CanBeStained => true;

    private SpriteRenderer bodyRenderer;
    /// <summary>One size for a cloth everywhere: on stations, on the counter and in someone's hands.</summary>
    public const float Size = 0.65f;

    private SpriteRenderer stainRenderer;
    private Sprite[] stainFrames;

    /// <summary>Stain removal progress 0..1 (set by the stain remover): the stain sprite fades with it.</summary>
    public void SetStainFade(float progress)
    {
        if (stainFrames == null || stainRenderer == null) return;
        stainRenderer.sprite = stainFrames[Mathf.Clamp((int)(progress * stainFrames.Length), 0, stainFrames.Length - 1)];
    }
    private SpriteRenderer brokenRenderer;
    private SpriteRenderer defectRenderer;
    private SpriteRenderer[] starRenderers;

    protected virtual void Awake()
    {
        if (profit == 0) profit = Data.profit;
        if (compensate == 0) compensate = Data.compensation;
        if (scoreGain == 0) scoreGain = Data.score;
        BuildVisual();
    }

    void Start()
    {
        RefreshVisual();
    }

    // ---------------- State machine ----------------

    public ProcessStep[] GetProcedure()
    {
        return Procedure;
    }

    public int StepIndex => stepIndex;

    /// <summary>The step this cloth expects next, or null when broken / finished / needs repair.</summary>
    public ProcessStep? NextStep
    {
        get
        {
            if (IsBroken || NeedsRepair) return null;
            if (isStained) return ProcessStep.StainRemoval;
            if (stepIndex >= Procedure.Length) return null;
            return Procedure[stepIndex];
        }
    }

    public void SetStained(bool stained)
    {
        isStained = stained && CanBeStained && !ReturnBagged;
        RefreshVisual();
        OnChanged?.Invoke(this);
    }

    /// <summary>
    /// Try to apply a process step. Returns true when the step was correct.
    /// A wrong step gives the cloth a defect (-1 star). Stain removal on a clean cloth does nothing.
    /// </summary>
    public bool TryProcess(ProcessStep step)
    {
        if (IsBroken || NeedsRepair || ReturnBagged) return false;

        if (step == ProcessStep.StainRemoval)
        {
            if (!isStained) return false;
            isStained = false;
            RefreshVisual();
            OnChanged?.Invoke(this);
            return true;
        }

        if (isStained)
        {
            AddDefect(Defect.SetStain, $"{DisplayName}: the stain got set! (remove stains first)");
            return false;
        }

        if (NextStep != step)
        {
            AddDefect(DefectFor(step), WrongStepReason(step));
            return false;
        }

        stepIndex++;
        if (stepIndex >= Procedure.Length) ChangeState(ClothState.Finished);
        else if (ProcessStepUtil.IsDry(step)) ChangeState(ClothState.Dried);
        else if (ProcessStepUtil.IsWash(step)) ChangeState(ClothState.Washed);
        else ChangeState(clothState); // iron etc. keeps the state, just refresh

        return true;
    }

    public static Defect DefectFor(ProcessStep wrongStep)
    {
        switch (wrongStep)
        {
            case ProcessStep.MachineWash:
            case ProcessStep.HandWash:
            case ProcessStep.MachineDry: return Defect.Shrunk;
            case ProcessStep.DryClean: return Defect.Faded;
            case ProcessStep.Iron: return Defect.Burnt;
            default: return Defect.Wrinkled; // rack, fold
        }
    }

    public static string DefectName(Defect d)
    {
        switch (d)
        {
            case Defect.SetStain: return "Set-in stain";
            case Defect.None: return "";
        }
        return d.ToString();
    }

    /// <summary>Flavour text when a wrong step damages this cloth. Cloth types can override it.</summary>
    protected virtual string WrongStepReason(ProcessStep step)
    {
        return $"{DisplayName} damaged by the {ProcessStepUtil.ShortName(step)} (wrong step)!";
    }

    /// <summary>Damage: -1 star and a defect to repair. The last star ruins the cloth.</summary>
    public void AddDefect(Defect d, string reason)
    {
        if (IsBroken) return;
        stars--;
        if (stars <= 0)
        {
            stars = 0;
            Break(reason + " It's ruined!");
            return;
        }
        defect = d;
        DefectReason = reason;
        RefreshVisual();
        OnChanged?.Invoke(this);
        OnDefect?.Invoke(this);
    }

    /// <summary>Repair Bench: fix the defect, the cloth continues where it was.</summary>
    public bool Repair()
    {
        if (!NeedsRepair) return false;
        if (defect == Defect.SetStain) isStained = false;
        defect = Defect.None;
        DefectReason = "";
        RefreshVisual();
        OnChanged?.Invoke(this);
        return true;
    }

    /// <summary>Random event: the cloth gets dirty again and must restart its procedure.</summary>
    public void MakeDirty()
    {
        if (IsBroken) return;
        isStained = true;
        stepIndex = 0;
        ChangeState(ClothState.NotHandled);
    }

    public void Break(string reason)
    {
        if (IsBroken) return;
        BrokenReason = reason;
        defect = Defect.None;
        ChangeState(ClothState.Broken);
    }

    public void ChangeState(ClothState state)
    {
        if (this.clothState == ClothState.Broken)
        {
            // A ruined cloth (no stars left / customer left) can not be reverted.
            return;
        }

        this.clothState = state;
        if (this.clothState == ClothState.Broken)
        {
            // no money yet: the customer is paid compensation when they collect it (OrderManager.Return)
            RefreshVisual();
            OnChanged?.Invoke(this);
            OnBroken?.Invoke(this);
            return;
        }
        // NOTE: profit / score are granted on delivery (see Deliver), not when Finished.
        RefreshVisual();
        OnChanged?.Invoke(this);
    }

    /// <summary>Called when a finished cloth is handed back to the customer. Amount is computed by OrderManager.</summary>
    /// <summary>Paid for and waiting on the counter for its customer (nobody else may take it).</summary>
    public bool AwaitingPickup { get; set; }

    /// <summary>Handed back as it is (ruined or unfinished), in a return bag: the customer is paid this much when
    /// they collect it. 0 = a normal delivery.</summary>
    public int ReturnCharge { get; private set; }
    private SpriteRenderer bagRenderer;
    private bool returned;

    /// <summary>Which bag it is in: green when done (packed), yellow handed back unfinished, red ruined; none while
    /// it is still being worked on.</summary>
    private string BagKey => returned || ReturnBagged ? (IsBroken ? "bag_ruined" : "bag_unfinished") : IsFinished ? "bag_done" : null;

    /// <summary>Bagged at the Pack station to go back as it is (ruined, or unfinished by the player's choice). Nothing
    /// more is done to it: it goes to the Pickup counter, where its customer is paid compensation.</summary>
    public bool ReturnBagged { get; private set; }

    /// <summary>Does this cloth go back in a return bag (ruined, damaged, or not done yet) rather than a green one?</summary>
    public bool IsReturnCase => IsBroken || NeedsRepair || !IsFinished;

    private bool bagging;

    /// <summary>The bag is going on at the Pack station: the red X goes, the red bag says it.</summary>
    public void SetBagging(bool on)
    {
        if (bagging == on) return;
        bagging = on;
        RefreshVisual();
    }

    public void BagForReturn()
    {
        ReturnBagged = true;
        RefreshVisual();
        OnChanged?.Invoke(this);
    }
    private WorldText chargeTag;

    public void MarkReturned(int charge)
    {
        ReturnCharge = charge;
        returned = true;
        RefreshVisual();
    }

    /// <summary>The red "-$X" over a return bag waiting on the counter (what its customer will be paid).</summary>
    public void ShowChargeTag()
    {
        if (ReturnCharge <= 0 || chargeTag != null) return;
        chargeTag = WorldText.Create(transform, new Vector2(0f, 0.66f), $"-${ReturnCharge}", 0.26f, HUD.Bad, 30);
    }

    public void ClearChargeTag()
    {
        if (chargeTag != null) Destroy(chargeTag.gameObject);
        chargeTag = null;
    }

    private void OnDestroy() => ClearChargeTag();

    public void Deliver(int cash, int score)
    {
        if (GameManager.Instance == null) return;
        GameManager.Instance.ModifyCash(cash);
        GameManager.Instance.ModifyScore(score);
        GameManager.Instance.ClothesDelivered++;
    }

    // Leader's original API: machines call these.
    public abstract void Wash(WashMethod method, Dictionary<string, object> args);
    public abstract void Dry(DryMethod method, Dictionary<string, object> args);

    // ---------------- IHoldable ----------------

    public void AttachTo(Transform anchor, int sortingOrder)
    {
        transform.SetParent(anchor, false);
        transform.localPosition = Vector3.zero;
        resting = false;
        SetSorting(sortingOrder);
        SetHidden(false);
        RefreshVisual();
        SetBadgeTransform(Quaternion.identity, Vector3.one);
    }

    public void Detach()
    {
        CurrentStation = null;
    }

    // ---------------- Visual ----------------

    private void BuildVisual()
    {
        bodyRenderer = gameObject.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite = PixelArt.Get(PixelArt.ClothKey(Type));

        // team stain sheets: a random kind per cloth, fading over 4 frames while it is being removed
        var kinds = ThirdPartyArt.StainKeys;
        stainFrames = ThirdPartyArt.TryGetAnim(kinds[UnityEngine.Random.Range(0, kinds.Length)]);
        stainRenderer = CreateLayer("Stain", stainFrames != null ? stainFrames[0] : PixelArt.Get("stain"), Vector2.zero);
        brokenRenderer = CreateLayer("Broken", PixelArt.Get("broken"), Vector2.zero);
        // badges (stars, defect mark) live under their own transform so a station that lays the cloth down
        // rotated or flattened can keep them upright (SetBadgeTransform)
        badges = new GameObject("Badges").transform;
        badges.SetParent(transform, false);
        defectRenderer = CreateLayer("Defect", PixelArt.Get("defect"), new Vector2(0.32f, 0.3f), badges);
        starRenderers = new SpriteRenderer[MaxStars];
        for (int i = 0; i < MaxStars; i++)
        {
            starRenderers[i] = CreateLayer("Star" + i, PixelArt.Get("star"), new Vector2(-0.3f + i * 0.3f, 0.62f), badges);
        }
        // while it lies on a counter / table: a tight shadow of its own outline, a pixel down and right, so it
        // looks laid down on the surface (a round shadow under it would make it look like it stands up)
        restShadow = CreateLayer("RestShadow", bodyRenderer.sprite, new Vector2(1.2f / 16f, -1.6f / 16f));
        restShadow.color = new Color(0.12f, 0.07f, 0.04f, 0.32f);
        restShadow.enabled = false;
        transform.localScale = Vector3.one * Size;
        SetSorting(5);
    }

    private SpriteRenderer restShadow;
    private bool resting;

    /// <summary>Lying on a surface (a counter, a table, a work bench): show the contact shadow under it.</summary>
    public void SetResting(bool on)
    {
        resting = on;
        // the light always comes from the top left of the screen, also on a turned station (the ironing board)
        if (restShadow != null)
        {
            restShadow.transform.localPosition = Vector3.zero;
            restShadow.transform.position += (Vector3)(new Vector2(1.2f, -1.6f) / 16f * Size);
        }
        RefreshVisual();
    }

    private Transform badges;

    /// <summary>Undo a station's rotation / flattening for the stars and defect mark (rot and scale are the
    /// inverse of what the station applies). Reset whenever the cloth is attached somewhere else.</summary>
    public void SetBadgeTransform(Quaternion rot, Vector3 scale)
    {
        if (badges == null) return;
        badges.localRotation = rot;
        badges.localScale = scale;
    }

    private SpriteRenderer CreateLayer(string name, Sprite sprite, Vector2 offset, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : transform, false);
        go.transform.localPosition = offset;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        return r;
    }

    public void SetSorting(int order)
    {
        if (bodyRenderer == null) return;
        bodyRenderer.sortingOrder = order;
        if (restShadow != null) restShadow.sortingOrder = order - 1;
        stainRenderer.sortingOrder = order + 1;
        brokenRenderer.sortingOrder = order + 2;
        defectRenderer.sortingOrder = order + 3;
        foreach (var s in starRenderers) s.sortingOrder = order + 4; // over the bag
        if (bagRenderer != null) bagRenderer.sortingOrder = order + 3;
    }

    private bool hidden;

    /// <summary>Hide the cloth completely (it is inside a closed machine). Placing it anywhere shows it again.</summary>
    public void SetHidden(bool on)
    {
        if (hidden == on) return;
        hidden = on;
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (bodyRenderer == null) return;
        bodyRenderer.enabled = !hidden;
        if (restShadow != null) restShadow.enabled = resting && !hidden;
        if (hidden)
        {
            stainRenderer.enabled = brokenRenderer.enabled = defectRenderer.enabled = false;
            foreach (var r in starRenderers) r.enabled = false;
            if (bagRenderer != null) bagRenderer.enabled = false;
            return;
        }
        bool inReturnBag = returned || ReturnBagged || bagging;
        stainRenderer.enabled = isStained && !IsBroken && !inReturnBag;
        brokenRenderer.enabled = IsBroken && !inReturnBag; // in its red bag the colour says it
        defectRenderer.enabled = NeedsRepair && !inReturnBag;
        string bag = BagKey;
        if (bag != null && bagRenderer == null)
        {
            bagRenderer = CreateLayer("Bag", PixelArt.Get(bag), Vector2.zero);
            bagRenderer.sortingOrder = bodyRenderer.sortingOrder + 3;
        }
        if (bagRenderer != null)
        {
            bagRenderer.enabled = bag != null;
            if (bag != null) bagRenderer.sprite = PixelArt.Get(bag);
        }
        bool showStars = stars < MaxStars && !IsBroken && !inReturnBag;
        for (int i = 0; i < starRenderers.Length; i++)
        {
            starRenderers[i].enabled = showStars;
            starRenderers[i].color = i < stars ? Color.white : new Color(0.2f, 0.2f, 0.25f, 0.8f);
        }
        bodyRenderer.color = IsBroken ? new Color(0.55f, 0.55f, 0.55f) : NeedsRepair ? new Color(0.85f, 0.8f, 0.75f) : Color.white;
        if (IsFinished) bodyRenderer.sprite = PixelArt.Get(PixelArt.ClothKey(Type) + "_folded");
        else bodyRenderer.sprite = PixelArt.Get(PixelArt.ClothKey(Type));
        // the shadow follows the outline of what is on top: the bag when it is in one
        if (restShadow != null) restShadow.sprite = bag != null ? bagRenderer.sprite : bodyRenderer.sprite;
    }
}
