using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Clothes lying on the floor (shot out of an overclocked machine). A cloth flies there in an arc, lands with a puff
/// and waits until a player picks it up (Space / E next to it, or a click). Nobody else touches it.
/// </summary>
public class FloorCloth : MonoBehaviour
{
    private static readonly List<ClothBase> OnFloor = new List<ClothBase>();

    public static int Count { get { OnFloor.RemoveAll(c => c == null || c.transform.parent != null); return OnFloor.Count; } }

    /// <summary>The cloth lying on the floor nearest to 'pos' within 'radius', or null.</summary>
    public static ClothBase FindNear(Vector2 pos, float radius)
    {
        OnFloor.RemoveAll(c => c == null || c.transform.parent != null);
        ClothBase best = null;
        float bd = radius;
        foreach (var c in OnFloor)
        {
            float d = Vector2.Distance(pos, c.transform.position);
            if (d <= bd) { bd = d; best = c; }
        }
        return best;
    }

    public static void PickedUp(ClothBase c)
    {
        OnFloor.Remove(c);
        var f = c != null ? c.GetComponent<FloorCloth>() : null;
        if (f != null) Destroy(f);
    }

    /// <summary>A free spot anywhere on the workshop floor 'min'..'max' units from 'from' (any direction, the
    /// distance spread evenly), not on a station or a wall.</summary>
    public static Vector2 LandingSpot(Vector2 from, float min, float max)
    {
        var room = RoomManager.BoundsOf(RoomManager.RoomOf(from));
        Vector2 best = from + Vector2.down * min;
        for (int i = 0; i < 24; i++)
        {
            float a = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            var p = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(min, max);
            if (p.y > room.yMax - 1.6f) continue; // up into the back wall: try another way
            p.x = Mathf.Clamp(p.x, room.xMin + 0.8f, room.xMax - 0.8f);
            p.y = Mathf.Clamp(p.y, room.yMin + 0.8f, room.yMax - 1.6f);
            bool blocked = false;
            foreach (var h in Physics2D.OverlapCircleAll(p, 0.45f))
                if (h.attachedRigidbody == null) { blocked = true; break; } // stations and walls (people move)
            if (!blocked) return p;
            best = p;
        }
        return best;
    }

    /// <summary>Throw a cloth (not held by anyone) from 'from' to 'to' in an arc; it stays on the floor there.</summary>
    public static void Launch(ClothBase cloth, Vector2 from, Vector2 to)
    {
        cloth.transform.SetParent(null, true);
        cloth.CurrentStation = null;
        cloth.SetHidden(false);
        cloth.SetResting(false);
        cloth.SetBadgeTransform(Quaternion.identity, Vector3.one);
        cloth.transform.localScale = Vector3.one * ClothBase.Size;
        var f = cloth.gameObject.AddComponent<FloorCloth>();
        f.from = from; f.to = to; f.t = 0f;
        float dist = Vector2.Distance(from, to);
        // quick, but always a clear arc: higher and longer for a long throw
        f.time = Mathf.Clamp(0.35f + dist * 0.07f, 0.45f, 1f);
        f.height = 1.1f + dist * 0.28f;
        f.shadow = new GameObject("FlightShadow").AddComponent<SpriteRenderer>();
        f.shadow.sprite = PixelArt.Get("tool_shadow");
        f.shadow.sortingOrder = -49;
        f.shadow.color = new Color(0f, 0f, 0f, 0.45f);
        f.spin = Random.Range(-720f, 720f);
        cloth.SetSorting(40); // flying over everything
        cloth.transform.position = from;
    }

    private Vector2 from, to;
    private float t, time, spin, height, trailIn;
    private SpriteRenderer shadow;
    private bool landed;
    private ClothBase cloth;

    private void Awake() => cloth = GetComponent<ClothBase>();
    private void OnDestroy() { if (shadow != null) Destroy(shadow.gameObject); }

    private void Update()
    {
        if (cloth == null || cloth.transform.parent != null) { Destroy(this); return; } // picked up / caught
        if (landed)
        {
            // a little bob so it is easy to spot on the floor
            float k = 1f + 0.05f * Mathf.Sin(Time.time * 5f + to.x);
            cloth.transform.localScale = Vector3.one * ClothBase.Size * k;
            return;
        }
        t += Time.deltaTime / time;
        float u = Mathf.Clamp01(t);
        float h = 4f * u * (1f - u) * height; // arc height
        var ground = Vector2.Lerp(from, to, u);
        cloth.transform.position = ground + Vector2.up * h;
        cloth.transform.localScale = Vector3.one * ClothBase.Size * (1f + 0.25f * h / height); // a bit bigger up high
        // its shadow slides along the floor, smaller the higher it flies, so the arc reads clearly
        if (shadow != null)
        {
            shadow.transform.position = ground + new Vector2(0f, -0.25f);
            shadow.transform.localScale = Vector3.one * Mathf.Lerp(2.6f, 1.3f, h / height);
        }
        trailIn -= Time.deltaTime;
        if (trailIn <= 0f)
        {
            trailIn = 0.05f;
            Fx.Steam(cloth.transform.position, 1);
        }
        cloth.transform.rotation = Quaternion.Euler(0f, 0f, spin * u);
        if (u >= 1f)
        {
            landed = true;
            cloth.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f));
            cloth.transform.position = to;
            cloth.transform.localScale = Vector3.one * ClothBase.Size;
            if (shadow != null) Destroy(shadow.gameObject);
            cloth.SetSorting(-50); // on the floor, under people and stations
            cloth.SetResting(true);
            Fx.Burst(to, new Color(0.85f, 0.8f, 0.7f), 6, 1.2f);
            AudioManager.Play(AudioManager.Sfx.PutDown, 0.7f, 0.8f);
            OnFloor.Add(cloth);
        }
    }
}
