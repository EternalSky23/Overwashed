using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Random event "soap spill": a slippery puddle on the floor. Walking through it is slow.
/// Stand next to it and hold E / mouse to mop it up.
/// </summary>
public class PuddleStation : Station
{
    private static readonly List<PuddleStation> All = new List<PuddleStation>();
    [SerializeField] private float mopTime = 1.5f;
    private float progress;
    private WorldBar bar;
    private WorldText hint;

    public static PuddleStation Create(Vector2 pos)
    {
        var go = new GameObject("SoapSpill");
        go.transform.position = pos;
        var p = go.AddComponent<PuddleStation>();
        p.Setup("Soap spill", "puddle", new Vector2(1.6f, 0.8f));
        p.body.sortingOrder = -50;
        p.Collider.isTrigger = true; // walkable
        Crowd.UnregisterProp(go); // flat on the floor: under everyone
        var shadow = go.transform.Find("Shadow");
        if (shadow != null) Destroy(shadow.gameObject); // flat on the floor
        p.bar = WorldBar.Create(go.transform, new Vector2(0f, 0.6f), 1.1f);
        p.bar.Show(false);
        p.hint = WorldText.Create(go.transform, new Vector2(0f, 0.85f), "Hold E: mop", 0.24f, Color.white, 31);
        return p;
    }

    private void Awake() => All.Add(this);
    private void OnDestroy() => All.Remove(this);

    /// <summary>Speed multiplier for something standing at pos (0.45 inside a puddle).</summary>
    public static float SpeedAt(Vector2 pos)
    {
        foreach (var p in All)
        {
            if (p != null && p.Collider != null && p.Collider.OverlapPoint(pos)) return 0.45f;
        }
        return 1f;
    }

    public static int Count => All.Count;

    public override void Interact(PlayerController player)
    {
        HUD.Toast("Hold E (or the mouse) next to the spill to mop it up.", HUD.Info);
    }

    public override bool WantsWork(PlayerController player) => true;

    public override void WorkHold(PlayerController player, float dt)
    {
        progress += dt / mopTime;
        bar.Show(true);
        bar.SetValue(progress, new Color(0.5f, 0.8f, 1f));
        if (progress >= 1f)
        {
            Fx.Burst(transform.position, new Color(0.7f, 0.9f, 1f), 10, 2f);
            HUD.Toast("Spill mopped up!", HUD.Good);
            Destroy(gameObject);
        }
    }
}
