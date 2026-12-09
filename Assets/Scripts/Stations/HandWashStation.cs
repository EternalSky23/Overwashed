using UnityEngine;

/// <summary>
/// Hand wash basin: put a cloth in, then mash E / click the mouse to scrub it clean.
/// With the team art the cloth lies in the water (the water surface is drawn over it) and bobs gently; every
/// scrub splashes (the sheet's ripple frames play once) and squishes the cloth, and suds build up with the progress.
/// </summary>
public class HandWashStation : Station
{
    protected override bool ClothLiesFlat => false; // hanging / in the water / inside the machine

    [SerializeField] private float progressPerScrub = 0.1f;
    private Slot slot;
    public override bool Animating => false;
    /// <summary>Calm water, or the ripple frames 1-3 for a moment after each scrub.</summary>
    public override int AnimFrame => splash > 0f ? 1 + Mathf.Min(2, (int)((SplashTime - splash) / (SplashTime / 3f))) : 0;
    private WorldText hint;

    private const float SplashTime = 0.36f;
    private const float FlatY = 0.68f; // the cloth lies flat in the water (seen at an angle)
    private float splash;
    private float squish;
    private Vector2 slotBase = new Vector2(0f, 0.05f);
    private SpriteRenderer water;
    private Sprite[] waterFrames;
    private readonly System.Collections.Generic.List<SpriteRenderer> suds = new System.Collections.Generic.List<SpriteRenderer>();
    private const int MaxSuds = 12;

    public void Init(float perScrub)
    {
        progressPerScrub = perScrub;
        waterFrames = ThirdPartyArt.BasinWater();
        if (waterFrames != null)
        {
            var (center, radii) = ThirdPartyArt.BasinWaterArea();
            slotBase = center;
            slot = AddSlot(slotBase, new Vector2(0f, 0.95f));
            water = new GameObject("Water").AddComponent<SpriteRenderer>();
            water.transform.SetParent(transform, false);
            water.sortingOrder = 9; // over the cloth (5) and its stain / stars (6-8)
            water.sprite = waterFrames[0];
            // suds: fixed spots on the water, shown one by one as the scrubbing goes on
            var rng = new System.Random(7);
            for (int i = 0; i < MaxSuds; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 0.35f + 0.6f * (float)Mathf.Sqrt((float)rng.NextDouble());
                var b = new GameObject("Suds" + i).AddComponent<SpriteRenderer>();
                b.transform.SetParent(transform, false);
                b.transform.localPosition = center + new Vector2(Mathf.Cos(a) * radii.x * r * 0.85f, Mathf.Sin(a) * radii.y * r * 0.8f);
                b.sprite = PixelArt.Get(i % 3 == 0 ? "suds_l" : "suds_s");
                b.sortingOrder = 10;
                b.enabled = false;
                suds.Add(b);
            }
        }
        else slot = AddSlot(slotBase, new Vector2(0f, 0.95f));
        hint = WorldText.Create(transform, new Vector2(0f, 1.3f), "", 0.24f, Color.white, 31);
    }

    public override bool WantsWork(PlayerController player)
    {
        return !slot.IsEmpty && !slot.Done && slot.Cloth != null && !slot.Cloth.IsBroken && !slot.Cloth.NeedsRepair;
    }

    public override void WorkPress(PlayerController player)
    {
        if (!WantsWork(player)) return;
        slot.Progress += progressPerScrub;
        AudioManager.Play(AudioManager.Sfx.Scrub, 0.7f, 0.45f, 0.12f);
        FloatingText.Spawn(slot.Anchor.position + (Vector3)Random.insideUnitCircle * 0.3f, "scrub!", new Color(0.6f, 0.85f, 1f), 0.5f);
        if (water != null)
        {
            splash = SplashTime;
            squish = 1f;
        }
        else slot.Anchor.localPosition = new Vector3(Random.Range(-0.08f, 0.08f), 0.05f + Random.Range(-0.05f, 0.05f), 0f);
        if (slot.Progress >= 0.999f)
        {
            slot.Progress = 1f;
            slot.Done = true;
            var cloth = slot.Cloth;
            cloth.Wash(WashMethod.HandWash, null);
            if (!cloth.IsBroken && !cloth.NeedsRepair)
            {
                Fx.Burst(slot.Anchor.position, new Color(0.6f, 0.85f, 1f), 12, 2.5f);
                HUD.Toast($"{cloth.DisplayName} hand washed!", HUD.Info);
            }
        }
    }

    protected override bool CanSwapOut(Slot s) => !s.IsEmpty && (s.Progress <= 0f || s.Done);

    protected override void Update()
    {
        base.Update();
        if (slot == null) return;
        bool active = WantsWork(null);
        slot.Bar.Show(!slot.IsEmpty && slot.Cloth != null && !slot.Cloth.IsBroken);
        slot.Bar.SetValue(slot.Progress, slot.Done ? HUD.Good : new Color(0.3f, 0.7f, 1f));
        hint.SetText(active ? "Mash E / Click!" : "");
        if (water != null) UpdateWater();
    }

    private void UpdateWater()
    {
        splash = Mathf.Max(0f, splash - Time.deltaTime);
        squish = Mathf.MoveTowards(squish, 0f, Time.deltaTime * 6f);
        water.sprite = waterFrames[AnimFrame];

        // the cloth floats: a slow bob and sway, squashed for a moment by each scrub
        float t = Time.time;
        float s = squish * squish;
        slot.Anchor.localPosition = slotBase + new Vector2(Mathf.Sin(t * 1.3f) * 0.015f + s * 0.03f * Mathf.Sin(t * 40f), Mathf.Sin(t * 2.1f) * 0.012f - s * 0.02f);
        slot.Anchor.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.1f) * 3f);
        var sc = new Vector3(1f + s * 0.1f, FlatY * (1f - s * 0.12f), 1f);
        slot.Anchor.localScale = sc;
        if (slot.Cloth != null) slot.Cloth.SetBadgeTransform(Quaternion.Inverse(slot.Anchor.localRotation), new Vector3(1f / sc.x, 1f / sc.y, 1f));

        // suds grow with the scrubbing; gone once it is washed (or the basin is empty)
        bool scrubbing = !slot.IsEmpty && !slot.Done;
        int shown = scrubbing ? Mathf.CeilToInt(slot.Progress * MaxSuds) : 0;
        for (int i = 0; i < suds.Count; i++)
        {
            suds[i].enabled = i < shown;
            if (i < shown) suds[i].transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * 3f + i));
        }
    }
}
