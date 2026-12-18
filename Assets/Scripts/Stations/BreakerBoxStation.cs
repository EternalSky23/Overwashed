using UnityEngine;

/// <summary>
/// The breaker box on the workshop's right wall. When the power is out (<see cref="PowerCut"/>) its red lamp blinks
/// and the lever is down: hold E here to switch the power back on.
/// </summary>
public class BreakerBoxStation : Station
{
    private static string WorkKeys => PlayerController.TwoPlayers ? "E / R-Shift" : "E";

    private SpriteRenderer lever, lamp;
    private WorldBar bar;
    private WorldText hint;
    private float progress;
    private bool retro;

    private Transform lit;

    public void Init()
    {
        // The cabinet and lever share the station's depth so a player in front covers them.
        // Only the outage beacon and work UI need to be outside the sorting group.
        lit = new GameObject("BreakerLit").transform;
        lit.position = transform.position;
        retro = body.sprite != null && body.sprite.texture.name == "breaker_retro";
        lever = Child("Lever", "breaker_lever", LeverPosition(1f), 30);
        if (retro) lever.transform.localScale = new Vector3(0.88f, 1.17f, 1f);
        lamp = Child("Lamp", "pip", retro ? new Vector2(-0.18f, 0.27f) : new Vector2(-0.22f, 0.4f), PowerCut.VeilOrder + 2); // its lamp blinks through the dark
        lamp.transform.localScale = Vector3.one * (retro ? 0.65f : 0.8f);
        if (retro)
        {
            // The foot reaches 46 pixels below the pivot on the 64 px/unit cabinet.
            const float bottom = -46f / 64f, top = 0.55f;
            Collider.size = new Vector2(0.88f, top - bottom);
            Collider.offset = new Vector2(0f, (top + bottom) * 0.5f);
            SetContactShadow(true, 0.78f, 0.14f, bottom);
        }
        bar = WorldBar.Create(lit, new Vector2(0f, 0.85f), 0.8f);
        bar.Show(false);
        hint = WorldText.Create(lit, new Vector2(0f, 1.1f), "", 0.22f, Color.white, 50);
    }

    private Vector2 LeverPosition(float up) => retro
        ? new Vector2(0.145f, Mathf.Lerp(-0.18f, 0.24f, up))
        : new Vector2(0.13f, Mathf.Lerp(-0.12f, 0.12f, up));

    private void OnDestroy()
    {
        if (lit != null) Destroy(lit.gameObject);
    }

    private SpriteRenderer Child(string name, string sprite, Vector2 at, int order)
    {
        var r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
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
        HUD.Toast(PowerCut.Out ? $"Hold {WorkKeys} here to switch the power back on." : $"The breaker box. If the power goes out, switch it back on here (hold {WorkKeys}).", HUD.Info);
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
        lever.transform.localPosition = LeverPosition(up);
        var lampParent = outNow ? lit : transform;
        if (lamp.transform.parent != lampParent) lamp.transform.SetParent(lampParent, false);
        bool blink = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.55f;
        lamp.color = outNow ? (blink ? new Color(1f, 0.25f, 0.2f) : new Color(0.4f, 0.1f, 0.1f)) : new Color(0.35f, 0.95f, 0.45f);
        hint.SetText(outNow ? $"Hold {WorkKeys}: power on" : "");
        hint.SetColor(new Color(1f, 0.85f, 0.4f));
    }

    private float lastWorked = -1f;
    private bool IsWorkedOn => Time.time - lastWorked < 0.15f;
}
