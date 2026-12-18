using UnityEngine;

/// <summary>
/// The breaker box on the workshop's right wall. When the power is out (<see cref="PowerCut"/>) its red lamp blinks
/// and the lever is down: hold E here to switch the power back on.
/// </summary>
public class BreakerBoxStation : Station
{
    private SpriteRenderer lever, lamp;
    private WorldBar bar;
    private WorldText hint;
    private float progress;

    private Transform lit;
    private SpriteRenderer litBody;

    public void Init()
    {
        // its own copy outside the station's sorting group. In a power cut the black veil covers it too - only its
        // blinking lamp is drawn over the veil, so the players can find the box in the dark
        lit = new GameObject("BreakerLit").transform;
        lit.position = transform.position;
        litBody = new GameObject("Body").AddComponent<SpriteRenderer>();
        litBody.transform.SetParent(lit, false);
        litBody.sprite = PixelArt.Get("breaker");
        litBody.sortingOrder = 29;
        lever = Child("Lever", "breaker_lever", new Vector2(0.13f, 0.05f), 30);
        lamp = Child("Lamp", "pip", new Vector2(-0.22f, 0.4f), PowerCut.VeilOrder + 2); // its lamp blinks through the dark
        lamp.transform.localScale = Vector3.one * 0.8f;
        bar = WorldBar.Create(lit, new Vector2(0f, 0.85f), 0.8f);
        bar.Show(false);
        hint = WorldText.Create(lit, new Vector2(0f, 1.1f), "", 0.22f, Color.white, 50);
    }

    private void OnDestroy()
    {
        if (lit != null) Destroy(lit.gameObject);
    }

    private SpriteRenderer Child(string name, string sprite, Vector2 at, int order)
    {
        var r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(lit, false);
        r.transform.localPosition = at;
        r.sprite = PixelArt.Get(sprite);
        r.sortingOrder = order;
        return r;
    }

    public override bool WantsWork(PlayerController player) => PowerCut.Out;

    public override void WorkPress(PlayerController player)
    {
        if (PowerCut.Out) AudioManager.Play(AudioManager.Sfx.Click, 0.6f);
    }

    public override void WorkHold(PlayerController player, float dt)
    {
        if (!PowerCut.Out) return;
        lastWorked = Time.time;
        progress += dt / Mathf.Max(0.1f, GameData.Balance.breakerTime);
        if (progress < 1f) return;
        progress = 0f;
        Fx.Burst(transform.position + Vector3.up * 0.2f, new Color(1f, 0.9f, 0.4f), 12, 2.2f);
        FloatingText.Spawn(transform.position + Vector3.up * 1.1f, "POWER ON!", HUD.Good);
        PowerCut.Instance.Restore();
    }

    public override void Interact(PlayerController player)
    {
        HUD.Toast(PowerCut.Out ? "Hold E here to switch the power back on." : "The breaker box. If the power goes out, switch it back on here (hold E).", HUD.Info);
    }

    protected override void Update()
    {
        base.Update();
        bool outNow = PowerCut.Out;
        // released halfway: the lever springs back
        if (outNow && progress > 0f && !IsWorkedOn) progress = Mathf.Max(0f, progress - Time.deltaTime * 1.5f);
        if (!outNow) progress = 0f;
        bar.Show(outNow && progress > 0f);
        bar.SetValue(progress, new Color(1f, 0.85f, 0.3f));
        // lever: down while tripped, pushed up as you hold E; up when the power is on
        float up = outNow ? progress : 1f;
        lever.transform.localPosition = new Vector2(0.13f, Mathf.Lerp(-0.12f, 0.12f, up));
        bool blink = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.55f;
        lamp.color = outNow ? (blink ? new Color(1f, 0.25f, 0.2f) : new Color(0.4f, 0.1f, 0.1f)) : new Color(0.35f, 0.95f, 0.45f);
        hint.SetText(outNow ? "Hold E: power on" : "");
        hint.SetColor(new Color(1f, 0.85f, 0.4f));
    }

    private float lastWorked = -1f;
    private bool IsWorkedOn => Time.time - lastWorked < 0.15f;
}
