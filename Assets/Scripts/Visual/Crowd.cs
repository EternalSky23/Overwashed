using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Draw order of everything that stands on the floor, and the personal space of people walking around.
///  - Characters (player, staff, customers, kids) and props (stations, rails, plants, the coffee corner) are each
///    one SortingGroup: a character with their hands and what they carry, a station with the clothes on it.
///  - Every frame, each pair that overlaps on screen is put in order:
///      two characters: the lower feet (nearer the camera) in front;
///      a character and a prop: the character is behind only when their feet are behind the prop's front edge
///        AND they stand straight behind it (beside a table they are next to it, so the table can't cut their
///        head); rails are long, so overlapping one is enough;
///      two props: the lower front edge in front.
///    Then every group gets the lowest order that is in front of everything it must cover (orders -40..24, room
///    for long chains in a busy shop: above the floor, puddles and kits (-45 and below), below bars (25-27) and
///    world texts (30+)).
///  - Labels and bars of a group are moved out of it (WorldOverlay) so a person in front never hides them.
///  - NPCs that walk keep a little distance from the others (Avoid).
/// </summary>
public class Crowd : MonoBehaviour
{
    private const int MinOrder = -40, MaxOrder = 24;
    /// <summary>The feet are this far below a character's position; the body is about this tall and wide.</summary>
    private const float FeetDrop = 0.5f, BodyHeight = 1.35f, BodyHalfWidth = 0.5f; // wide enough for what they hold
    /// <summary>How far inside a prop's left/right edge a character's middle must be to count as behind it.</summary>
    private const float SideInset = 0.1f;
    /// <summary>How close two characters may come (their feet), in units.</summary>
    public const float Space = 0.6f;

    private class Item
    {
        public Transform t;
        public SortingGroup g;
        public bool character;
        /// <summary>Crawling under a rail (a kid): drawn behind the rail's bars, so it reads as under them.</summary>
        public bool crawling;
        // props
        public Renderer r;
        public Collider2D c;
        public float lift;
        public bool wide;
        // per frame
        public Rect box;
        public float baseY;
        public int level;
        public int state; // depth search: 0 new, 1 on the current path, 2 done
        public readonly List<Item> behind = new List<Item>(); // things this one must be drawn over
    }

    private static readonly List<Item> items = new List<Item>();
    private static Crowd instance;

    private static void Ensure()
    {
        if (instance != null) return;
        instance = new GameObject("Crowd").AddComponent<Crowd>();
        DontDestroyOnLoad(instance.gameObject);
    }

    private static SortingGroup GroupOf(GameObject go)
    {
        var g = go.GetComponent<SortingGroup>();
        if (g == null) g = go.AddComponent<SortingGroup>();
        g.sortingOrder = MinOrder;
        return g;
    }

    /// <summary>A character that walks around (call before creating its labels / bars).</summary>
    /// <summary>The characters (player, staff, customers, kids) standing inside r.</summary>
    public static void CharactersIn(Rect r, List<Transform> into)
    {
        into.Clear();
        foreach (var i in items)
            if (i.character && i.t != null && i.t.gameObject.activeInHierarchy && r.Contains(i.t.position)) into.Add(i.t);
    }

    /// <summary>Is any character (player, staff, customer, kid) standing inside r?</summary>
    public static bool AnyCharacterIn(Rect r)
    {
        foreach (var i in items) if (i.character && i.t != null && r.Contains(i.t.position)) return true;
        return false;
    }

    public static void Register(GameObject go)
    {
        Ensure();
        items.Add(new Item { t = go.transform, g = GroupOf(go), character = true });
    }

    /// <summary>Something solid on the floor that characters can walk behind or in front of (call before creating
    /// its labels / bars). Its front edge is the bottom of the collider (or, without one, the bottom of the
    /// picture + 'lift', skipping a soft bottom edge). 'wide' = long and thin (a rail): no "beside it".</summary>
    public static void RegisterProp(Renderer r, Collider2D c = null, float lift = 0.15f, bool wide = false)
    {
        Ensure();
        items.Add(new Item { t = r.transform, g = GroupOf(r.gameObject), r = r, c = c, lift = lift, wide = wide });
    }

    /// <summary>A character crawls under a rail (or stops): it is drawn behind the rail while doing so.</summary>
    public static void SetCrawling(GameObject go, bool on)
    {
        foreach (var i in items) if (i.t == go.transform) i.crawling = on;
    }

    /// <summary>Flat on the floor after all (a spill): no group, drawn under everyone.</summary>
    public static void UnregisterProp(GameObject go)
    {
        items.RemoveAll(i => i.t == go.transform);
        var g = go.GetComponent<SortingGroup>();
        if (g != null) DestroyImmediate(g);
    }

    /// <summary>A step from 'pos' to 'next', bent away from anyone standing too close (not 'self'). Near the
    /// goal it stops bending, so someone can always reach their spot (a line spot, a station).</summary>
    public static Vector2 Avoid(Transform self, Vector2 next, Vector2 goal)
    {
        if ((goal - next).sqrMagnitude < Space * Space) return next;
        Vector2 push = Vector2.zero;
        foreach (var m in items)
        {
            if (!m.character || m.t == null || m.t == self || !m.t.gameObject.activeInHierarchy) continue;
            Vector2 d = next - (Vector2)m.t.position;
            float dist = d.magnitude;
            if (dist >= Space) continue;
            // straight on top of someone: step sideways
            Vector2 dir = dist > 0.001f ? d / dist : Vector2.right;
            push += dir * (Space - dist);
        }
        return next + push * Mathf.Clamp01(Time.deltaTime * 10f);
    }

    private void LateUpdate()
    {
        items.RemoveAll(i => i.t == null || (!i.character && i.r == null));

        foreach (var i in items)
        {
            i.behind.Clear();
            i.level = 0;
            if (i.character)
            {
                Vector2 p = i.t.position;
                i.baseY = p.y - FeetDrop;
                i.box = new Rect(p.x - BodyHalfWidth, i.baseY - 0.1f, BodyHalfWidth * 2f, BodyHeight + 0.1f);
            }
            else
            {
                Bounds b = i.r.bounds;
                i.box = new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
                i.baseY = i.c != null ? i.c.bounds.min.y : b.min.y + i.lift;
            }
        }

        // who covers whom, for every overlapping pair
        for (int a = 0; a < items.Count; a++)
        {
            var A = items[a];
            if (!Visible(A)) continue;
            for (int b = a + 1; b < items.Count; b++)
            {
                var B = items[b];
                if (!Visible(B) || !A.box.Overlaps(B.box)) continue;
                if (InFront(A, B)) A.behind.Add(B); else B.behind.Add(A);
            }
        }

        // lowest order that is over everything it covers = the longest chain of things under it (depth-first;
        // an edge that would close a loop - people covering each other in a ring - is left out)
        foreach (var i in items) i.state = 0;
        foreach (var i in items) Depth(i);
        foreach (var i in items)
        {
            i.g.sortingOrder = MinOrder + i.level;
            if (i.level > PeakLevel) PeakLevel = i.level;
        }
    }

    /// <summary>Overlapping pairs drawn the wrong way round right now (for the tests): who should be in front
    /// is not drawn over the other one.</summary>
    private static int Depth(Item i)
    {
        if (i.state == 2) return i.level;
        if (i.state == 1) return -1; // loop: ignore this edge
        i.state = 1;
        int l = 0;
        foreach (var under in i.behind)
        {
            int d = Depth(under);
            if (d >= 0) l = Mathf.Max(l, d + 1);
        }
        i.level = Mathf.Min(MaxOrder - MinOrder, l);
        i.state = 2;
        return i.level;
    }

    public static void ResetPeak() => PeakLevel = 0;

    /// <summary>Deepest chain of covering seen so far (for the tests: how much of the order range is used).</summary>
    public static int PeakLevel { get; private set; }

    public static int WrongPairs(out string example)
    {
        int n = 0;
        example = null;
        foreach (var a in items)
            foreach (var b in a.behind)
                if (a.g != null && b.g != null && a.g.sortingOrder <= b.g.sortingOrder)
                {
                    n++;
                    if (example == null)
                        example = $"{a.t.name} ({a.g.sortingOrder}, base {a.baseY:0.00}{(a.crawling ? ", ducking" : "")}) should be over "
                            + $"{b.t.name} ({b.g.sortingOrder}, base {b.baseY:0.00}{(b.crawling ? ", ducking" : "")}); {b.t.name} covers "
                            + string.Join(", ", b.behind.ConvertAll(x => $"{x.t.name} {x.baseY:0.00}{(x.crawling ? " ducking" : "")}"));
                }
        return n;
    }

    private static bool Visible(Item i)
    {
        if (!i.t.gameObject.activeInHierarchy) return false;
        if (i.character) return true;
        return i.r.enabled && !(i.c != null && i.c.isTrigger);
    }

    /// <summary>Is A drawn over B (they overlap on screen)?</summary>
    private static bool InFront(Item a, Item b)
    {
        if (a.character && !b.character) return !CharacterBehind(a, b);
        if (!a.character && b.character) return CharacterBehind(b, a);
        // a thin post standing beside a bigger prop (a rope post at the end of a counter) is drawn over it, like a
        // person beside it: otherwise counter over post over someone behind the post over the counter is a loop
        if (!a.character && !b.character)
        {
            if (Thin(a) && !Thin(b) && Beside(a, b)) return true;
            if (Thin(b) && !Thin(a) && Beside(b, a)) return false;
        }
        // two characters or two props: the one standing lower on screen is nearer
        return a.baseY < b.baseY || (a.baseY == b.baseY && a.t.GetInstanceID() < b.t.GetInstanceID());
    }

    private static bool Thin(Item p) => !p.wide && p.box.width < 0.8f;

    /// <summary>Is the thin prop t beside prop p (its middle off p's sides), not in front of or behind it?</summary>
    private static bool Beside(Item t, Item p)
    {
        float x = t.t.position.x;
        return x < p.box.xMin + SideInset || x > p.box.xMax - SideInset;
    }

    private static bool CharacterBehind(Item ch, Item prop)
    {
        // ducking under the rope (feet at the rope line, not still in front of it): the rope and its posts in front
        // (rope over kid over post over rope would be a loop)
        if (ch.crawling && ch.baseY > prop.baseY - 0.4f && (prop.wide || prop.box.width < 0.8f)) return true;
        if (ch.baseY <= prop.baseY) return false; // feet in front of its front edge
        if (prop.wide || prop.box.width < 0.8f) return true; // a thin post is in front of anyone behind it
        // ducking at the rope beside a counter: plain depth (counter over post over kid; "beside it, so in front"
        // would close a loop)
        if (ch.crawling) return true;
        float x = ch.t.position.x;
        return x >= prop.box.xMin + SideInset && x <= prop.box.xMax - SideInset;
    }
}

/// <summary>A label / bar that belongs to a character or prop but is drawn outside its SortingGroup (so nobody
/// standing in front hides it). It follows its owner and goes away with it.</summary>
public class WorldOverlay : MonoBehaviour
{
    private Transform owner;
    private Vector3 offset;

    /// <summary>Take 't' (a child at localPos) out of its owner's group when the owner has one.</summary>
    public static void Detach(Transform t, Transform owner, Vector2 localPos)
    {
        if (owner == null || owner.GetComponentInParent<SortingGroup>() == null) return;
        var o = t.gameObject.AddComponent<WorldOverlay>();
        o.owner = owner;
        o.offset = localPos;
        t.SetParent(null, false);
        o.Follow();
    }

    private void Follow() => transform.position = owner.position + offset;

    private void OnEnable()
    {
        if (owner != null) Follow();
    }

    private void LateUpdate()
    {
        if (owner == null) { Destroy(gameObject); return; }
        Follow();
    }
}
