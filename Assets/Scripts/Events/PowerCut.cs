using UnityEngine;

/// <summary>
/// Random event: the breaker trips and the workshop loses power. The room goes dark and every machine there stops
/// where it is (running ones pause, finished ones stop counting towards mold / smoke). Nothing is lost, but the
/// machine plan is thrown off until someone walks to the breaker box on the right wall and holds E to switch the
/// power back on. The front desk keeps its power.
/// </summary>
public class PowerCut : MonoBehaviour
{
    public static PowerCut Instance { get; private set; }
    /// <summary>The workshop has no power right now.</summary>
    public static bool Out => Instance != null && Instance.isOut;
    /// <summary>Seconds since the power went out (0 when it is on).</summary>
    public static float OutFor => Out ? Time.time - Instance.outSince : 0f;

    private bool isOut;
    private float outSince;
    private SpriteRenderer dark;
    private float alpha;

    private const float DarkAlpha = 0.45f;

    public static PowerCut Create()
    {
        var go = new GameObject("PowerCut");
        var pc = go.AddComponent<PowerCut>();
        Instance = pc;
        // a dark veil over the workshop (drawn over the room and its people, under the labels and the breaker box)
        var r = RoomManager.BackBounds;
        pc.dark = new GameObject("PowerCutDark").AddComponent<SpriteRenderer>();
        pc.dark.transform.SetParent(go.transform, false);
        pc.dark.sprite = PixelArt.Get("white");
        pc.dark.sortingOrder = 28;
        pc.dark.transform.position = r.center;
        pc.dark.transform.localScale = new Vector3(r.width / pc.dark.sprite.bounds.size.x, r.height / pc.dark.sprite.bounds.size.y, 1f);
        pc.dark.color = new Color(0.04f, 0.03f, 0.1f, 0f);
        return pc;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>The breaker trips. False when the power is already out.</summary>
    public bool Trip()
    {
        if (isOut) return false;
        isOut = true;
        outSince = Time.time;
        AudioManager.Play(AudioManager.Sfx.Beep, 0.8f, 0.5f);
        HUD.Banner("POWER CUT!", HUD.Bad);
        HUD.Toast("Power cut in the workshop! The machines stopped. Hold E at the breaker box on the right wall to switch it back on.", HUD.Bad);
        return true;
    }

    /// <summary>The breaker is switched back on: the machines carry on where they stopped.</summary>
    public void Restore()
    {
        if (!isOut) return;
        isOut = false;
        AudioManager.Play(AudioManager.Sfx.MachineStart, 0.8f);
        HUD.Toast($"Power's back on! The machines carry on (it was out for {Mathf.RoundToInt(Time.time - outSince)}s).", HUD.Good);
    }

    private void Update()
    {
        float target = 0f;
        if (isOut)
        {
            // the lights flicker for a moment as they go, then stay dark
            float t = Time.time - outSince;
            target = t < 0.6f ? (Mathf.Repeat(t * 9f, 1f) < 0.5f ? DarkAlpha : 0.1f) : DarkAlpha;
            alpha = t < 0.6f ? target : Mathf.MoveTowards(alpha, target, Time.deltaTime * 2f);
        }
        else alpha = Mathf.MoveTowards(alpha, 0f, Time.deltaTime * 1.5f);
        dark.color = new Color(0.04f, 0.03f, 0.1f, alpha);
        dark.enabled = alpha > 0.001f;
    }
}
