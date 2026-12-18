using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Random event "Foam Apocalypse": a running washer bursts and foam pours out over the floor in front of it. After a
/// few seconds the bubble clumps start to creep across the floor to the drain in the workshop floor, where they are
/// swallowed one by one; the event is over when the last clump is gone. On any clump the players slide like on ice:
/// a bit faster, slow to turn and slow to stop - so the stream of foam on its way to the drain is slippery too.
/// Warning first (idea from tonyxax's foam spill): for foamWarning seconds the washer bubbles and the patch where the
/// foam will land is marked faintly on the floor (not slippery yet), so the players can step out of the way.
/// </summary>
public class FoamBurst : MonoBehaviour
{
    private static readonly List<FoamBurst> All = new List<FoamBurst>();

    /// <summary>The floor drain the foam flows to (set when the workshop is built).</summary>
    public static Vector2 Drain = new Vector2(-3.6f, -2.3f);
    private const float SwallowDist = 0.12f;
    private const float ShrinkDist = 0.9f; // clumps get smaller from here on, as they pour into the drain

    private class Blob
    {
        public SpriteRenderer r;
        public Vector2 pos, spread;  // where it is now; where it lands when the foam bursts out
        public float size, phase, speed, side;
        public bool gone;
        public float Scale => size * Mathf.Clamp01(Vector2.Distance(pos, Drain) / ShrinkDist * 0.7f + 0.3f);
    }

    private readonly List<Blob> blobs = new List<Blob>();
    private Vector2 origin;
    private float age;
    private MachineStation washer;
    private float puffIn, gulpIn;
    private float warnLeft; // seconds until the foam bursts out (the warning)

    /// <summary>Still bubbling in the washer: the patch is marked, the floor is not slippery yet.</summary>
    public bool Warning => warnLeft > 0f;

    public static bool AnyActive { get { All.RemoveAll(f => f == null); return All.Count > 0; } }
    /// <summary>A washer is bubbling (the warning before the foam bursts out).</summary>
    public static bool AnyWarning { get { foreach (var f in All) if (f != null && f.Warning) return true; return false; } }

    /// <summary>How slippery the floor is here: 0 dry, 1 on a clump of foam.</summary>
    public static float SlipAt(Vector2 pos)
    {
        foreach (var f in All)
        {
            if (f == null) continue;
            foreach (var b in f.blobs)
                if (!f.Warning && !b.gone && f.Grown > 0.3f && Vector2.Distance(pos, b.pos) < 0.6f * b.Scale) return 1f;
        }
        return 0f;
    }

    /// <summary>Tests: clumps left, and their average distance to the drain.</summary>
    public int BlobsLeft { get { int n = 0; foreach (var b in blobs) if (!b.gone) n++; return n; } }
    public float MeanDrainDistance
    {
        get
        {
            float s = 0f; int n = 0;
            foreach (var b in blobs) if (!b.gone) { s += Vector2.Distance(b.pos, Drain); n++; }
            return n > 0 ? s / n : 0f;
        }
    }
    public Vector2 Origin => origin;

    private float Grown => Mathf.Clamp01(age / 1f); // the burst spreads out in the first second

    public static FoamBurst Create(MachineStation washer)
    {
        var bc = GameData.Balance;
        var go = new GameObject("FoamBurst");
        var f = go.AddComponent<FoamBurst>();
        f.washer = washer;
        // on the walkway in front of the washer (inside the workshop)
        var room = RoomManager.BackBounds;
        Vector2 c = (Vector2)washer.transform.position + new Vector2(0f, -1.6f);
        c.x = Mathf.Clamp(c.x, room.xMin + bc.foamRadius * 0.6f, room.xMax - bc.foamRadius * 0.6f);
        f.origin = c;
        go.transform.position = c;
        int n = bc.foamBlobs;
        for (int i = 0; i < n; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            float d = Mathf.Sqrt(Random.value) * 0.92f * bc.foamRadius;
            var r = new GameObject("Foam").AddComponent<SpriteRenderer>();
            r.transform.SetParent(go.transform, false);
            r.sprite = PixelArt.Get(i % 3 == 0 ? "foam_blob_b" : "foam_blob");
            r.sortingOrder = -60; // on the floor, under people and stations
            r.flipX = Random.value < 0.5f;
            var b = new Blob
            {
                r = r, pos = c, spread = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f) * d,
                size = 0.8f + Random.value * 0.6f, phase = Random.value * 6f,
                // different speeds, so the foam stretches into a stream on its way to the drain
                speed = bc.foamFlow * Random.Range(0.7f, 1.3f), side = Random.Range(-1f, 1f),
            };
            f.blobs.Add(b);
        }
        All.Add(f);
        f.warnLeft = bc.foamWarning;
        if (f.Warning)
        {
            var top = washer.transform.position + Vector3.up * 0.2f;
            FloatingText.Spawn(top + Vector3.up * 1f, "BUBBLING...", new Color(0.7f, 0.9f, 1f), 1.1f);
            AudioManager.Play(AudioManager.Sfx.Scrub, 0.6f, 0.5f);
            HUD.Toast($"The {washer.Title} is bubbling - it's about to foam over! Step away from it.", HUD.Warn);
        }
        else f.Burst();
        f.Draw();
        return f;
    }

    /// <summary>The foam bursts out of the washer (after the warning).</summary>
    private void Burst()
    {
        if (washer == null) return;
        var top = washer.transform.position + Vector3.up * 0.2f;
        for (int i = 0; i < 3; i++) Fx.Steam(top, 6);
        Fx.Burst(top, new Color(0.85f, 0.95f, 1f), 18, 3.2f);
        FloatingText.Spawn(top + Vector3.up * 1f, "FOAM!", new Color(0.7f, 0.9f, 1f), 1.3f);
        AudioManager.Play(AudioManager.Sfx.Spray, 0.9f, 0.7f);
        HUD.Toast($"The {washer.Title} foamed over - the floor is slippery!", HUD.Warn);
    }

    private void OnDestroy() => All.Remove(this);

    private void Draw()
    {
        foreach (var b in blobs)
        {
            if (b.gone) { b.r.enabled = false; continue; }
            if (Warning)
            {
                // the warning: where the foam will land, marked faintly (blinking)
                b.r.transform.position = b.spread;
                b.r.transform.localScale = Vector3.one * b.size * 0.55f;
                b.r.color = new Color(1f, 1f, 1f, Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? 0.35f : 0.18f);
                continue;
            }
            b.r.color = Color.white;
            b.r.transform.position = b.pos;
            float wobble = 1f + 0.06f * Mathf.Sin(Time.time * 3f + b.phase);
            b.r.transform.localScale = Vector3.one * b.Scale * wobble * Mathf.Lerp(0.3f, 1f, Grown);
        }
    }

    private void Update()
    {
        if (!FocusTime.Active) Step(Time.deltaTime); // frozen like everything else in focus time
        Draw();
    }

    private void Step(float dt)
    {
        var bc = GameData.Balance;
        if (Warning)
        {
            // bubbles out of the washer's door, then it bursts
            warnLeft -= dt;
            puffIn -= dt;
            if (puffIn <= 0f && washer != null)
            {
                puffIn = 0.2f;
                Fx.Steam(washer.transform.position + new Vector3(Random.Range(-0.35f, 0.35f), 0.1f, 0f), 1);
            }
            if (!Warning) Burst();
            return;
        }
        age += dt;
        bool hurry = age > bc.foamTime; // safety net: never lasts forever
        foreach (var b in blobs)
        {
            if (b.gone) continue;
            if (age < 1f) { b.pos = Vector2.Lerp(origin, b.spread, Grown); continue; }
            // creep to the drain, weaving a little from side to side
            var to = Drain - b.pos;
            float dist = to.magnitude;
            var dir = to / Mathf.Max(0.001f, dist);
            var across = new Vector2(-dir.y, dir.x) * Mathf.Sin(age * 2.2f + b.phase) * 0.35f * Mathf.Clamp01(dist - 0.5f);
            // a bit quicker close to the drain, like water being sucked in
            // it creeps off at once, super slowly, and picks up speed (still slow) over foamRamp seconds
            float ramp = Mathf.Lerp(0.06f, 1f, Mathf.SmoothStep(0f, 1f, (age - 1f) / bc.foamRamp));
            float v = b.speed * ramp * (hurry ? 4f : 1f) * (dist < ShrinkDist ? 1.6f : 1f);
            b.pos += (dir + across * (0.5f + 0.5f * b.side)) * v * dt;
            if (Vector2.Distance(b.pos, Drain) < SwallowDist + 0.05f)
            {
                b.gone = true;
                if (gulpIn <= 0f)
                {
                    gulpIn = 0.25f;
                    Fx.Burst(Drain, new Color(0.9f, 0.97f, 1f), 3, 0.9f);
                }
            }
        }
        gulpIn -= dt;
        // bubbles still coming out of the washer's door while the foam is in front of it
        puffIn -= dt;
        if (age < 3f && puffIn <= 0f && washer != null)
        {
            puffIn = 0.35f;
            Fx.Steam(washer.transform.position + new Vector3(Random.Range(-0.3f, 0.3f), -0.1f, 0f), 1);
        }
        if (BlobsLeft == 0)
        {
            FloatingText.Spawn((Vector3)Drain + Vector3.up * 0.6f, "drained", new Color(0.7f, 0.9f, 1f), 0.9f);
            Destroy(gameObject);
        }
    }

    /// <summary>Closing time: the foam goes (and nobody keeps sliding behind the result screen).</summary>
    public static void ClearAll() => DebugClearAll();

    /// <summary>Tests: remove every foam patch at once.</summary>
    public static void DebugClearAll()
    {
        foreach (var f in new List<FoamBurst>(All)) if (f != null) Destroy(f.gameObject);
        All.Clear();
    }
}
