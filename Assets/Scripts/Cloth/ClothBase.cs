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

/// <summary>What went wrong with a cloth. A defective cloth must be fixed at the Fix Bench first.</summary>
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
/// <see cref="Defect"/>, which has to be fixed at the Fix Bench before it can continue. Losing the last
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
    /// <summary>Everything wrong with it, oldest first (they can stack: e.g. shrunk in the washer, then moldy
    /// because it was left in there). The Fix Bench fixes them one after another, oldest first.</summary>
    private readonly List<Defect> defects = new List<Defect>();

    public bool IsBroken => clothState < 0;
    public bool IsFinished => clothState == ClothState.Finished;
    public bool IsStained => isStained;
    public ClothState State => clothState;
    public int Profit => profit;
    public int Compensate => compensate;
    public int ScoreGain => scoreGain;
    public int Stars => stars;
    /// <summary>The defect the Fix Bench fixes next: the first in the fix order (see FixRank).</summary>
    public Defect CurrentDefect
    {
        get
        {
            var best = Defect.None;
            int bestRank = int.MaxValue;
            foreach (var d in defects)
            {
                int r = FixRank(d);
                if (r < bestRank) { best = d; bestRank = r; } // a tie: the older one
            }
            return best;
        }
    }

    /// <summary>
    /// The order the Fix Bench works in: clean it first, then mend, then dye, then reshape.
    /// 1 mold (it spreads; brushing it first would smear the spores), 2 stains (before any heat: steam sets a stain),
    /// 3 sew up scorches / singes (on clean cloth), 4 re-dye (after sewing: the new thread takes the colour too),
    /// 5 steam wrinkles / a shrunk cloth back into shape (the finishing touch).
    /// A sweater is knitted: it is steamed back to size BEFORE it is sewn (a patch sewn on the shrunk knit would be
    /// pulled crooked when it is stretched), so for a sweater steam is 3, sewing 4 and dye 5.
    /// </summary>
    public int FixRank(Defect d)
    {
        bool knit = Type == ClothType.Sweater;
        switch (d)
        {
            case Defect.Moldy: return 1;
            case Defect.SetStain: return StainRank;
            case Defect.Burnt:
            case Defect.Overheated: return knit ? 4 : 3;
            case Defect.Faded: return knit ? 5 : 4;
            case Defect.Wrinkled:
            case Defect.Shrunk: return knit ? 3 : 5;
            default: return 9;
        }
    }

    /// <summary>A stain (fresh or set in) comes right after mold in the fix order.</summary>
    public const int StainRank = 2;

    /// <summary>Fix Bench: the stain is the next thing to fix (it comes before the defect with the best rank).</summary>
    public bool NextFixIsStain => isStained && !IsBroken && (defects.Count == 0 || FixRank(CurrentDefect) > StainRank);
    /// <summary>The newest defect (what just happened).</summary>
    public Defect LastDefect => defects.Count > 0 ? defects[defects.Count - 1] : Defect.None;
    public IReadOnlyList<Defect> Defects => defects;
    public int DefectCount => defects.Count;
    public bool HasDefect(Defect d) => defects.Contains(d);
    public bool NeedsRepair => defects.Count > 0 && !IsBroken;
    /// <summary>Its defects in the fix order.</summary>
    public List<Defect> DefectsInFixOrder
    {
        get
        {
            var list = new List<Defect>(defects);
            list.Sort((a, b) => FixRank(a) != FixRank(b) ? FixRank(a).CompareTo(FixRank(b)) : defects.IndexOf(a).CompareTo(defects.IndexOf(b)));
            return list;
        }
    }

    /// <summary>All its defects in a few words, in the fix order, e.g. "moldy and shrunk".</summary>
    public string DefectList
    {
        get
        {
            var names = new List<string>();
            foreach (var d in DefectsInFixOrder) names.Add(DefectName(d).ToLower());
            return string.Join(" and ", names);
        }
    }
    /// <summary>The defect to fix next, and how many more after it: "Shrunk", "Shrunk +1".</summary>
    public string DefectShort => defects.Count == 0 ? "" : DefectName(CurrentDefect) + (defects.Count > 1 ? $" +{defects.Count - 1}" : "");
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

    /// <summary>Which of its colours this cloth is (0..PixelArt.ClothColors-1, random per cloth).</summary>
    public int ColorIndex { get; private set; }
    /// <summary>Its art key in its colour, e.g. "cloth_tshirt_c2" (add "_folded" for the packed stack).</summary>
    public string ArtKey => PixelArt.ClothKey(Type, ColorIndex);

    public void SetColor(int color)
    {
        ColorIndex = Mathf.Clamp(color, 0, PixelArt.ClothColors - 1);
        if (bodyRenderer != null) RefreshVisual();
    }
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
    /// <summary>Back to the whole stain (a new stain, or scrubbing stopped halfway and starts over).</summary>
    public void ResetStainFade() => SetStainFade(0f);
    /// <summary>Which stain picture is shown (0 = the whole stain); tests.</summary>
    public int StainFrameIndex => stainFrames == null || stainRenderer == null ? 0 : System.Array.IndexOf(stainFrames, stainRenderer.sprite);

    public void SetStainFade(float progress)
    {
        if (stainFrames == null || stainRenderer == null) return;
        stainRenderer.sprite = stainFrames[Mathf.Clamp((int)(progress * stainFrames.Length), 0, stainFrames.Length - 1)];
    }
    private SpriteRenderer brokenRenderer;
    private SpriteRenderer defectRenderer;

    // ---- what the defect looks like on the cloth (it fades while it is fixed at the Fix Bench) ----
    private readonly List<SpriteRenderer> markRenderers = new List<SpriteRenderer>(); // mold, scorch, singe, wrinkles (one per defect)
    private SpriteRenderer fadeRenderer;  // faded: a white copy of the cloth over it
    private float fixProgress;
    private const float ShrunkSize = 0.78f;

    /// <summary>Fix Bench: how far the defect is fixed (0..1). The mark fades, a shrunk cloth stretches back,
    /// a faded one gets its colour back.</summary>
    public void SetFixProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (Mathf.Approximately(progress, fixProgress)) return;
        fixProgress = progress;
        RefreshVisual();
    }

    /// <summary>The mark drawn on the cloth for a defect (null: none, or shown another way).</summary>
    public static string DefectMarkKey(Defect d)
    {
        switch (d)
        {
            case Defect.Moldy: return "mark_mold";
            case Defect.Burnt: return "mark_scorch";
            case Defect.Overheated: return "mark_singe";
            case Defect.Wrinkled: return "mark_wrinkle";
            default: return null; // shrunk: smaller; faded: paler; set-in stain: the stain itself
        }
    }

    /// <summary>Size of the cloth itself (1 = normal; a shrunk one is smaller until it is stretched back).</summary>
    public float BodySize => !NeedsRepair || !HasDefect(Defect.Shrunk) ? 1f
        : CurrentDefect == Defect.Shrunk ? Mathf.Lerp(ShrunkSize, 1f, Step4(fixProgress)) : ShrunkSize;

    /// <summary>Fixing goes in 4 visible steps (pixel art: no smooth fades).</summary>
    private static float Step4(float p) => Mathf.Floor(p * 4f) / 4f;

    private static readonly Dictionary<Sprite, Sprite> silhouettes = new Dictionary<Sprite, Sprite>();

    /// <summary>A white copy of a sprite (same outline), laid over a faded cloth to make it look washed out.
    /// Null when the sprite's texture can't be read.</summary>
    private static Sprite Silhouette(Sprite s)
    {
        if (s == null) return null;
        if (silhouettes.TryGetValue(s, out var w)) return w;
        w = null;
        if (s.texture != null && s.texture.isReadable)
        {
            var r = s.textureRect;
            int x = (int)r.x, y = (int)r.y, wd = (int)r.width, ht = (int)r.height;
            var px = s.texture.GetPixels(x, y, wd, ht);
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, px[i].a);
            var tex = new Texture2D(wd, ht, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply();
            w = Sprite.Create(tex, new Rect(0, 0, wd, ht), new Vector2(s.pivot.x / r.width, s.pivot.y / r.height), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
        silhouettes[s] = w;
        return w;
    }

    private void ApplyDefectLook(bool visible)
    {
        // only the defect being fixed fades; the ones after it stay as they are
        float progressLeft = 1f - Step4(fixProgress);
        float Left(Defect d) => d == CurrentDefect ? progressLeft : 1f;
        int used = 0;
        if (visible && NeedsRepair)
        {
            foreach (var d in defects)
            {
                string key = DefectMarkKey(d);
                if (key == null) continue;
                if (used == markRenderers.Count)
                {
                    var r = CreateLayer("DefectMark" + used, null, Vector2.zero);
                    r.sortingOrder = bodyRenderer.sortingOrder + 2;
                    markRenderers.Add(r);
                }
                var m = markRenderers[used++];
                m.sprite = PixelArt.Get(key);
                m.color = new Color(1f, 1f, 1f, Left(d));
                m.enabled = true;
            }
        }
        for (int i = used; i < markRenderers.Count; i++) markRenderers[i].enabled = false;
        bool faded = visible && NeedsRepair && HasDefect(Defect.Faded);
        var white = faded ? Silhouette(bodyRenderer.sprite) : null;
        fadeRenderer.enabled = white != null;
        float left = faded ? Left(Defect.Faded) : 1f;
        if (white != null)
        {
            fadeRenderer.sprite = white;
            fadeRenderer.color = new Color(1f, 1f, 1f, 0.55f * left);
        }
        // no readable texture: fall back to a see-through cloth
        if (faded && white == null) bodyRenderer.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.55f, left));

        // shrunk: the cloth itself is drawn smaller (Sliced with no border = the whole sprite scaled)
        float size = visible ? BodySize : 1f;
        SetBodySize(bodyRenderer, size);
        if (restShadow != null) SetBodySize(restShadow, size);
        fadeRenderer.transform.localScale = Vector3.one * size;
    }

    private static void SetBodySize(SpriteRenderer r, float size)
    {
        if (r.sprite == null) return;
        if (Mathf.Approximately(size, 1f)) { r.drawMode = SpriteDrawMode.Simple; return; }
        r.drawMode = SpriteDrawMode.Sliced;
        r.size = (Vector2)r.sprite.bounds.size * size;
    }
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
        if (isStained) ResetStainFade();
        RefreshVisual();
        OnChanged?.Invoke(this);
    }

    /// <summary>
    /// Try to apply a process step. Returns true when the step was correct.
    /// A wrong step gives the cloth a defect (-1 star). Stain removal on a clean cloth does nothing.
    /// </summary>
    public bool TryProcess(ProcessStep step)
    {
        if (IsBroken || ReturnBagged) return false;

        // the Fix Bench scrubs a stain off in its turn, also on a cloth that still has a defect to fix after it
        if (step == ProcessStep.StainRemoval)
        {
            if (!isStained) return false;
            isStained = false;
            RefreshVisual();
            OnChanged?.Invoke(this);
            return true;
        }
        if (NeedsRepair) return false;

        if (isStained)
        {
            AddDefect(Defect.SetStain, $"{DisplayName}: the stain got set! (remove stains first)", true);
            return false;
        }

        if (NextStep != step)
        {
            AddDefect(DefectFor(step), WrongStepReason(step), true);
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

    /// <summary>What a station this cloth must never go to does to it ("Sweater shrank in the dryer!"), or null when
    /// the cloth type has nothing special to say about the step (tutorial: the stations to stay away from).</summary>
    public string DangerReason(ProcessStep step)
    {
        string r = WrongStepReason(step);
        return r == $"{DisplayName} damaged by the {ProcessStepUtil.ShortName(step)} (wrong step)!" ? null : r;
    }

    /// <summary>Flavour text when a wrong step damages this cloth. Cloth types can override it.</summary>
    protected virtual string WrongStepReason(ProcessStep step)
    {
        return $"{DisplayName} damaged by the {ProcessStepUtil.ShortName(step)} (wrong step)!";
    }

    /// <summary>Damage: -1 star and a defect to repair. The last star ruins the cloth.</summary>
    /// <param name="wrongStep">Put into the wrong station (or washed while stained): the Nano Detergent event
    /// protects against exactly this, not against fires, mold or the iron.</param>
    public void AddDefect(Defect d, string reason, bool wrongStep = false)
    {
        if (IsBroken) return;
        if (wrongStep && RandomEventManager.NanoActive)
        {
            string next = NextStep.HasValue ? $" Next: {ProcessStepUtil.ShortName(NextStep.Value)}." : "";
            HUD.Toast($"Nano shield protected {DisplayName}.{next}", HUD.Info);
            return;
        }
        stars--;
        if (stars <= 0)
        {
            stars = 0;
            Break(reason + " It's ruined!");
            return;
        }
        // a new kind of damage is added to the list (the same kind again just costs the star)
        if (defects.Count == 0) fixProgress = 0f;
        if (!defects.Contains(d)) defects.Add(d);
        DefectReason = reason;
        RefreshVisual();
        OnChanged?.Invoke(this);
        OnDefect?.Invoke(this);
    }

    /// <summary>Fix Bench: fix the next defect in the fix order. When none is left the cloth continues where it was.</summary>
    public bool Repair()
    {
        if (!NeedsRepair) return false;
        var d = CurrentDefect;
        defects.Remove(d);
        if (d == Defect.SetStain) isStained = false;
        if (defects.Count == 0) DefectReason = "";
        fixProgress = 0f;
        RefreshVisual();
        OnChanged?.Invoke(this);
        return true;
    }

    /// <summary>Random event: the cloth gets dirty again and must restart its procedure.</summary>
    public void MakeDirty()
    {
        if (IsBroken) return;
        isStained = true;
        ResetStainFade(); // a fresh, whole stain (not the last speck of one scrubbed off before)
        stepIndex = 0;
        ChangeState(ClothState.NotHandled);
    }

    public void Break(string reason)
    {
        if (IsBroken) return;
        BrokenReason = reason;
        defects.Clear();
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
    private string OwnBagKey => returned || ReturnBagged ? (IsBroken ? "bag_ruined" : "bag_unfinished") : IsFinished ? "bag_done" : null;

    /// <summary>A bag holding several clothes of one order takes the colour of the worst one in it.</summary>
    private string BagKey
    {
        get
        {
            string worst = OwnBagKey;
            if (worst == null || bagContents.Count == 0) return worst;
            int Rank(string k) => k == "bag_ruined" ? 2 : k == "bag_unfinished" ? 1 : 0;
            foreach (var c in bagContents)
            {
                var k = c != null ? c.OwnBagKey : null;
                if (k != null && Rank(k) > Rank(worst)) worst = k;
            }
            return worst;
        }
    }

    // ---------------- Orders of several clothes ----------------

    private readonly List<ClothBase> bagContents = new List<ClothBase>();

    /// <summary>The other clothes of its order packed into this one's bag (on the Bag Hooks).</summary>
    public IReadOnlyList<ClothBase> BagContents => bagContents;
    /// <summary>The bag this cloth was put into (null = it is not inside another cloth's bag).</summary>
    public ClothBase BagCarrier { get; private set; }
    /// <summary>Part of an order of several clothes.</summary>
    public bool MultiOrder => Order != null && Order.Items.Count > 1;
    /// <summary>Clothes in this bag (itself included).</summary>
    public int BundleCount => 1 + bagContents.Count;
    /// <summary>All the clothes of its order are in this bag (always true for an order of one).</summary>
    public bool BundleComplete => !MultiOrder || BundleCount >= Order.Items.Count;

    /// <summary>This cloth and the ones packed into its bag.</summary>
    public IEnumerable<ClothBase> Bundle
    {
        get
        {
            yield return this;
            foreach (var c in bagContents) if (c != null) yield return c;
        }
    }

    /// <summary>Put another packed cloth of the same order into this one's bag: it rides along, out of sight.</summary>
    public void AddToBag(ClothBase other)
    {
        if (other == null || other == this || bagContents.Contains(other)) return;
        bagContents.Add(other);
        other.BagCarrier = this;
        other.CurrentStation = null;
        other.AwaitingPickup = false;
        other.transform.SetParent(transform, false);
        other.transform.localPosition = Vector3.zero;
        other.SetHidden(true);
        RefreshVisual();
        OnChanged?.Invoke(this);
    }

    // the order tag: "#7" on a chip in the order's colour, on every cloth of an order of several (and "#7 2/3" on
    // its bag)
    private SpriteRenderer tagChip;
    private TextMesh tagText, tagShadow;

    /// <summary>Show / update the order tag (after the cloth joined its order).</summary>
    public void RefreshTag() => UpdateTag();

    private void UpdateTag()
    {
        if (BlindSteam.Active && !hidden) { if (tagChip != null) tagChip.gameObject.SetActive(false); return; }
        // on the Bag Hooks the rack itself shows "2/3" over each hook (the tags would overlap there)
        bool show = MultiOrder && !hidden && BagCarrier == null && !(CurrentStation is BagRackStation);
        if (!show)
        {
            if (tagChip != null) tagChip.gameObject.SetActive(false);
            return;
        }
        if (tagChip == null)
        {
            tagChip = CreateLayer("OrderTag", PixelArt.Get("tag_chip"), new Vector2(-0.34f, -0.42f), badges);
            tagShadow = TagMesh(tagChip.transform, new Vector2(0.02f, -0.02f), new Color(0f, 0f, 0f, 0.8f));
            tagText = TagMesh(tagChip.transform, Vector2.zero, Color.white);
            SetSorting(bodyRenderer.sortingOrder);
        }
        tagChip.gameObject.SetActive(true);
        bool bag = OwnBagKey != null;
        string text = bag ? $"#{Order.Id} {BundleCount}/{Order.Items.Count}" : $"#{Order.Id}";
        tagChip.color = Order.TagColor;
        // the chip stretches with the text
        tagChip.transform.localScale = new Vector3(bag ? 2.1f : 1f, 1f, 1f);
        tagText.transform.localScale = tagShadow.transform.localScale = new Vector3(1f / tagChip.transform.localScale.x, 1f, 1f);
        tagText.text = tagShadow.text = text;
    }

    private static TextMesh TagMesh(Transform parent, Vector2 offset, Color color)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        var tm = go.AddComponent<TextMesh>();
        tm.font = WorldText.DefaultFont;
        tm.fontSize = 48;
        tm.characterSize = 0.2f * 10f / tm.fontSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        go.GetComponent<MeshRenderer>().sharedMaterial = WorldText.DefaultFont.material;
        return tm;
    }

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
        GameManager.Instance.AddPay(cash);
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
        fixProgress = 0f; // a half-done fix starts over (the Fix Bench sets it again while it works)
        ResetStainFade(); // the same for a half-scrubbed stain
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
        bodyRenderer.sprite = PixelArt.Get(ArtKey);

        // team stain sheets: a random kind per cloth, fading over 4 frames while it is being removed
        var kinds = ThirdPartyArt.StainKeys;
        stainFrames = ThirdPartyArt.TryGetAnim(kinds[UnityEngine.Random.Range(0, kinds.Length)]);
        stainRenderer = CreateLayer("Stain", stainFrames != null ? stainFrames[0] : PixelArt.Get("stain"), Vector2.zero);
        brokenRenderer = CreateLayer("Broken", PixelArt.Get("broken"), Vector2.zero);
        fadeRenderer = CreateLayer("Faded", null, Vector2.zero);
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
        fadeRenderer.sortingOrder = order + 1;
        foreach (var m in markRenderers) m.sortingOrder = order + 2;
        brokenRenderer.sortingOrder = order + 2;
        defectRenderer.sortingOrder = order + 3;
        foreach (var s in starRenderers) s.sortingOrder = order + 4; // over the bag
        if (bagRenderer != null) bagRenderer.sortingOrder = order + 3;
        if (tagChip != null)
        {
            tagChip.sortingOrder = order + 5;
            tagShadow.GetComponent<MeshRenderer>().sortingOrder = order + 6;
            tagText.GetComponent<MeshRenderer>().sortingOrder = order + 7;
        }
    }

    private bool hidden;

    /// <summary>Hide the cloth completely (it is inside a closed machine). Placing it anywhere shows it again.</summary>
    public void SetHidden(bool on)
    {
        if (hidden == on) return;
        hidden = on;
        RefreshVisual();
    }

    /// <summary>Redraw (a random event changed how clothes look).</summary>
    public void RefreshLook() => RefreshVisual();

    private void RefreshVisual()
    {
        if (bodyRenderer == null) return;
        bodyRenderer.enabled = !hidden;
        if (restShadow != null) restShadow.enabled = resting && !hidden;
        if (!hidden && BlindSteam.Active)
        {
            // blind steam: wrapped in a puff of steam - no type, stars, stain, bag or order tag
            stainRenderer.enabled = brokenRenderer.enabled = defectRenderer.enabled = false;
            foreach (var m in markRenderers) m.enabled = false;
            fadeRenderer.enabled = false;
            foreach (var r in starRenderers) r.enabled = false;
            if (bagRenderer != null) bagRenderer.enabled = false;
            if (tagChip != null) tagChip.gameObject.SetActive(false);
            bodyRenderer.color = Color.white;
            bodyRenderer.sprite = PixelArt.Get(BlindSteam.PuffKey);
            if (restShadow != null) restShadow.sprite = bodyRenderer.sprite;
            return;
        }
        if (hidden)
        {
            stainRenderer.enabled = brokenRenderer.enabled = defectRenderer.enabled = false;
            foreach (var m in markRenderers) m.enabled = false;
            fadeRenderer.enabled = false;
            foreach (var r in starRenderers) r.enabled = false;
            if (bagRenderer != null) bagRenderer.enabled = false;
            UpdateTag();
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
        bodyRenderer.color = IsBroken ? new Color(0.55f, 0.55f, 0.55f) : Color.white;
        if (IsFinished) bodyRenderer.sprite = PixelArt.Get(ArtKey + "_folded");
        else bodyRenderer.sprite = PixelArt.Get(ArtKey);
        // the shadow follows the outline of what is on top: the bag when it is in one
        if (restShadow != null) restShadow.sprite = bag != null ? bagRenderer.sprite : bodyRenderer.sprite;
        ApplyDefectLook(!inReturnBag);
        UpdateTag();
    }
}
