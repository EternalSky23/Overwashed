using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The double swing door between the front desk and the workshop: the leaves swing the way someone walks through
/// (away into the workshop going up, out towards you coming down) and spring back shut with a little wobble.
/// Purely visual: the opening in the wall is always passable.
/// </summary>
public class SwingDoor : MonoBehaviour
{
    /// <summary>Where someone pushes the door (around the opening, both sides).</summary>
    private Rect sense;
    /// <summary>Behind everyone (the passage, leaves shut or swung away) and the frame in front (posts, header, leaves
    /// swung out): someone already past the door line is drawn behind the frame, like walking into the wall.</summary>
    private SpriteRenderer sr, frontSr;
    private readonly Sprite[] frames = new Sprite[PixelArt.SwingDoorFrames];
    private readonly Sprite[] frontFrames = new Sprite[PixelArt.SwingDoorFrames];
    private readonly List<Transform> near = new List<Transform>();
    private readonly Dictionary<Transform, float> lastY = new Dictionary<Transform, float>();
    /// <summary>-1 open towards the viewer .. 0 shut .. 1 open away (into the workshop).</summary>
    public float Angle { get; private set; }
    private float vel, push = 1f;
    private Vector2 doorway;
    /// <summary>The door line: the floor at its foot.</summary>
    public float FloorY { get; private set; }
    public int FrameOrder => frontSr.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder;

    /// <summary>For the tests: is someone at feet position drawn the right way round against the frame (behind it
    /// when past the door line inside the opening, over it in front of it)? true when they don't overlap.</summary>
    public bool LayeredRightFor(Transform who)
    {
        var g = who.GetComponent<UnityEngine.Rendering.SortingGroup>();
        var fg = frontSr.GetComponent<UnityEngine.Rendering.SortingGroup>();
        if (g == null || fg == null) return true;
        Vector2 p = who.position;
        float feet = p.y - 0.5f;
        if (Mathf.Abs(p.x - transform.position.x) > 0.9f || feet > frontSr.bounds.max.y || p.y + 0.9f < frontSr.bounds.min.y) return true;
        bool behind = feet > FloorY + 0.02f;
        bool front = feet < FloorY - 0.02f;
        if (behind) return fg.sortingOrder > g.sortingOrder;
        if (front) return g.sortingOrder > fg.sortingOrder;
        return true;
    }

    /// <param name="floor">front desk floor line at the foot of the door</param>
    public static SwingDoor Create(float x, float floor)
    {
        var go = new GameObject("SwingDoor");
        go.transform.position = new Vector2(x, floor - PixelArt.SwingDoorFloor / 16f + PixelArt.SwingDoorH / 32f);
        var d = go.AddComponent<SwingDoor>();
        d.sr = go.AddComponent<SpriteRenderer>();
        for (int i = 0; i < d.frames.Length; i++)
        {
            d.frames[i] = PixelArt.Get("swing_door_" + i);
            d.frontFrames[i] = PixelArt.Get("swing_door_front_" + i);
        }
        d.sr.sprite = d.frames[PixelArt.SwingDoorClosed];
        d.sr.sortingOrder = -90; // the passage: everyone walking through is drawn over it
        d.frontSr = new GameObject("SwingDoorFrame").AddComponent<SpriteRenderer>();
        d.frontSr.transform.SetParent(go.transform, false);
        d.frontSr.sprite = d.frontFrames[PixelArt.SwingDoorClosed];
        // its front edge is the door line (the floor at its foot): feet past it -> behind the frame
        Crowd.RegisterProp(d.frontSr, null, PixelArt.SwingDoorFloor / 16f, true);
        d.sense = new Rect(x - 0.75f, floor - 0.9f, 1.5f, 3.2f);
        d.doorway = new Vector2(x, floor + 0.6f);
        d.FloorY = floor;
        return d;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        // someone in the doorway pushes it open the way they are walking (up = away, down = towards the viewer)
        Crowd.CharactersIn(sense, near);
        bool someone = near.Count > 0;
        // the one nearest the opening decides which way it swings
        float best = float.MaxValue;
        foreach (var t in near)
        {
            float y = t.position.y;
            float d = Vector2.Distance(t.position, doorway);
            float dir = 0f;
            if (!lastY.TryGetValue(t, out float was)) dir = y > doorway.y ? -1f : 1f; // just came: from which side
            else if (Mathf.Abs(y - was) > 0.0005f) dir = y > was ? 1f : -1f;
            lastY[t] = y;
            if (dir != 0f && d < best) { best = d; push = dir; }
        }
        if (!someone) lastY.Clear();

        // a spring: pushed open hard, swinging back shut with a wobble when let go
        float target = someone ? push : 0f;
        float k = someone ? 260f : 140f;
        vel += (target - Angle) * k * dt;
        vel *= Mathf.Exp(-(someone ? 16f : 7f) * dt);
        Angle = Mathf.Clamp(Angle + vel * dt, -1f, 1f);
        if (Mathf.Abs(Angle) >= 1f) vel = 0f;

        int f = PixelArt.SwingDoorClosed + Mathf.RoundToInt(Angle * PixelArt.SwingDoorClosed);
        f = Mathf.Clamp(f, 0, frames.Length - 1);
        sr.sprite = frames[f];
        frontSr.sprite = frontFrames[f];
    }
}
