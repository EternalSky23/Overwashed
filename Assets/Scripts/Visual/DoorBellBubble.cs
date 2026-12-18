using UnityEngine;

/// <summary>
/// A speech bubble with a bell in it over the workshop's door (the middle door to the front desk): someone is
/// waiting at a counter and nobody is at the front. A picture instead of the old "DING! A customer wants to..."
/// message. It pops up with the bell ringing, the bell rings again each time a customer rings it.
/// </summary>
public class DoorBellBubble : MonoBehaviour
{
    private static DoorBellBubble instance;

    private const float BubbleW = 1.3f;   // units
    private SpriteRenderer bubble, bell;
    private Sprite bellIdle, bellRing;
    private const float ShowTime = 1.8f; // seconds the bubble stays after a ring
    private float shown, ringLeft, showLeft;

    public static void Create()
    {
        if (instance != null) return;
        instance = new GameObject("DoorBellBubble").AddComponent<DoorBellBubble>();
        instance.transform.position = RoomManager.BackDoor + new Vector2(0f, 0.55f);
        instance.Build();
    }

    /// <summary>A customer rang the bell at a counter.</summary>
    public static void Ring()
    {
        if (instance != null) { instance.ringLeft = 0.6f; instance.showLeft = ShowTime; }
    }

    private void Build()
    {
        bubble = new GameObject("Bubble").AddComponent<SpriteRenderer>();
        bubble.transform.SetParent(transform, false);
        bubble.sprite = BubbleSprite();
        bubble.sortingOrder = 70;
        bell = new GameObject("Bell").AddComponent<SpriteRenderer>();
        bell.transform.SetParent(transform, false);
        bell.transform.localPosition = new Vector2(0f, 0.62f); // the middle of the box (above the tail)
        bell.sortingOrder = 71;
        bellIdle = BellSprite("Art/Overwashed/front/service_bell_idle");
        bellRing = BellSprite("Art/Overwashed/front/service_bell_ring") ?? bellIdle;
        if (bellIdle == null) bellIdle = bellRing = PixelArt.Get("deco_clock"); // never empty
        bell.sprite = bellIdle;
        transform.localScale = Vector3.zero;
    }

    private static Sprite BellSprite(string path)
    {
        var t = Resources.Load<Texture2D>(path);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width / 0.62f, 0, SpriteMeshType.FullRect);
    }

    /// <summary>White rounded box with a dark outline and a little tail at the bottom (pointing at the door).</summary>
    private static Sprite BubbleSprite()
    {
        const int w = 44, h = 36, body = 30, r = 6, tail = 6;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var line = new Color32(58, 48, 52, 255);
        var fill = new Color32(255, 253, 247, 255);
        var px = new Color32[w * h];
        int top = h - 1, bottom = h - body; // the box: rows bottom..top (from the bottom of the texture)
        bool InBox(int x, int y)
        {
            if (x < 0 || x >= w || y < bottom || y > top) return false;
            int cx = Mathf.Clamp(x, r, w - 1 - r), cy = Mathf.Clamp(y, bottom + r, top - r);
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r + 0.5f;
        }
        bool InTail(int x, int y)
        {
            if (y >= bottom || y < bottom - tail) return false;
            float half = (y - (bottom - tail)) * 0.5f + 0.5f; // narrows to a point downwards
            return Mathf.Abs(x - (w - 1) * 0.5f) <= half;
        }
        bool In(int x, int y) => InBox(x, y) || InTail(x, y);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!In(x, y)) continue;
                bool edge = !In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1);
                px[y * w + x] = edge ? line : fill;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), w / BubbleW, 0, SpriteMeshType.FullRect);
    }


    private static bool AnyoneAtFront
    {
        get
        {
            foreach (var p in PlayerController.All)
                if (p != null && RoomManager.RoomOf(p.transform.position) == Room.Front) return true;
            return false;
        }
    }

    private void Update()
    {
        // only when a customer rings (and nobody is at the front to hear it): pops up, rings, goes away
        showLeft -= Time.deltaTime;
        bool want = showLeft > 0f && !AnyoneAtFront;
        shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.deltaTime * 5f);
        float pop = shown <= 0f ? 0f : 1f + 0.18f * Mathf.Sin(shown * Mathf.PI); // a little overshoot coming in
        float breathe = 1f + 0.03f * Mathf.Sin(Time.time * 3f);
        transform.localScale = Vector3.one * (shown >= 1f ? breathe : Mathf.SmoothStep(0f, 1f, shown) * pop);

        ringLeft -= Time.deltaTime;
        bool ringing = ringLeft > 0f;
        bell.sprite = ringing ? bellRing : bellIdle;
        bell.transform.localRotation = Quaternion.Euler(0f, 0f, ringing ? Mathf.Sin(Time.time * 40f) * 12f : 0f);
    }
}
