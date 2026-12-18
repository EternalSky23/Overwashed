using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Walking around things for NPCs (Runner, Folder, kid). The player can't walk through stations, rails or walls
/// (physics); NPCs move by script, so without this they cut straight through tables and machines.
///
/// A grid over the room (0.25 units) marks where a character's feet can stand: the same circle as the player's
/// body (radius 0.3, 0.15 below the centre) must not touch a solid static collider (stations, walls, rails).
/// A* finds a path on it, then each frame the agent heads for the farthest path point it can reach in a straight
/// line (a circle cast), so the walk looks smooth instead of following the grid.
/// The grid of a room is cached and rebuilt every few seconds (a station bought in the shop appears).
/// A kid (canCrawl) may crawl under the low rails between the counters (CrawlUnder): slowly, so the path finder
/// counts those cells as expensive and the kid ducks while passing.
/// </summary>
public class NavPath
{
    /// <summary>Extra path cost of a cell under a rail (crawling is slow: the kid prefers a free way round).</summary>
    private const float CrawlCost = 4f;
    private readonly bool canCrawl;

    public NavPath(bool canCrawl = false) { this.canCrawl = canCrawl; }

    private const float Cell = 0.25f, FeetDrop = 0.15f, Radius = 0.3f;
    /// <summary>Within this distance of the goal walk straight to it (goals like a door or a spot right next to a
    /// station may touch something solid themselves).</summary>
    private const float Near = 0.8f;
    private const float GridLife = 3f, Repath = 1f;

    private readonly List<Vector2> points = new List<Vector2>();
    private Vector2 goal = new Vector2(float.MaxValue, 0f);
    private float repathIn;

    /// <summary>Where to head for now, on the way from pos to target.</summary>
    public Vector2 Next(Vector2 pos, Vector2 target)
    {
        if ((target - pos).sqrMagnitude < Near * Near || Clear(pos, target, canCrawl)) { points.Clear(); goal = target; return target; }

        repathIn -= Time.deltaTime;
        if ((target - goal).sqrMagnitude > 0.04f || repathIn <= 0f || points.Count == 0)
        {
            goal = target;
            repathIn = Repath;
            Find(pos, target, points, canCrawl);
            if (points.Count == 0) return target; // no way found: walk straight (as before)
        }
        // skip ahead to the farthest point in plain sight
        for (int i = Mathf.Min(points.Count - 1, 10); i > 0; i--)
        {
            if (Clear(pos, points[i], canCrawl)) { points.RemoveRange(0, i); break; }
        }
        if (points.Count > 1 && (points[0] - pos).sqrMagnitude < 0.01f) points.RemoveAt(0);
        return points[0];
    }

    // ---------------- geometry ----------------

    private static bool Solid(Collider2D c, bool crawl = false)
        => c != null && !c.isTrigger && c.attachedRigidbody == null && !(crawl && c.GetComponent<CrawlUnder>() != null);

    /// <summary>Can feet stand at p (character centre)? crawl = a kid, who may be under a rail.</summary>
    public static bool Free(Vector2 p, bool crawl = false)
    {
        var hits = Physics2D.OverlapCircleAll(p + Vector2.down * FeetDrop, Radius);
        foreach (var h in hits) if (Solid(h, crawl)) return false;
        return true;
    }

    /// <summary>Is someone standing at p (character centre) under a low rail (crawling)? reach > 0: or that close
    /// to one (to duck before getting there).</summary>
    public static bool UnderRail(Vector2 p, float reach = 0f)
    {
        var hits = Physics2D.OverlapCircleAll(p + Vector2.down * FeetDrop, Radius * 0.6f + reach);
        foreach (var h in hits) if (h != null && !h.isTrigger && h.GetComponent<CrawlUnder>() != null) return true;
        return false;
    }

    /// <summary>The rope line within reach of the feet of someone at p (character centre), or null.</summary>
    public static CrawlUnder RopeNear(Vector2 p, float reach)
    {
        foreach (var h in Physics2D.OverlapCircleAll(p + Vector2.down * FeetDrop, reach))
            if (h != null && !h.isTrigger && h.TryGetComponent(out CrawlUnder r)) return r;
        return null;
    }

    /// <summary>Can a character walk from a to b in a straight line?</summary>
    public static bool Clear(Vector2 a, Vector2 b, bool crawl = false)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.001f) return true;
        Vector2 feet = a + Vector2.down * FeetDrop;
        var hits = Physics2D.CircleCastAll(feet, Radius * 0.95f, d / len, len);
        foreach (var h in hits)
        {
            if (!Solid(h.collider, crawl)) continue;
            // already touching it (pushed in): fine to step away or along it, not further into it
            if (h.distance <= 0f && Vector2.Dot(d, feet - h.collider.ClosestPoint(feet)) >= 0f) continue;
            return false;
        }
        return true;
    }

    // ---------------- grid + A* ----------------

    private class Grid
    {
        public Rect area;
        public int w, h;
        public bool[] free;
        /// <summary>Free for a kid: only a low rail is in the way (crawl under it).</summary>
        public bool[] crawl;
        public float builtAt;
    }

    private static readonly Dictionary<Room, Grid> grids = new Dictionary<Room, Grid>();

    private static Grid GridOf(Room room)
    {
        if (grids.TryGetValue(room, out var g) && Time.time - g.builtAt < GridLife && g.builtAt <= Time.time) return g;
        Rect r = RoomManager.BoundsOf(room);
        g = new Grid { area = r, w = Mathf.CeilToInt(r.width / Cell), h = Mathf.CeilToInt(r.height / Cell), builtAt = Time.time };
        g.free = new bool[g.w * g.h];
        g.crawl = new bool[g.w * g.h];
        for (int y = 0; y < g.h; y++)
            for (int x = 0; x < g.w; x++)
            {
                var p = CellPos(g, x, y);
                bool free = Free(p);
                g.free[y * g.w + x] = free;
                g.crawl[y * g.w + x] = !free && Free(p, true);
            }
        grids[room] = g;
        return g;
    }

    private static Vector2 CellPos(Grid g, int x, int y) => g.area.min + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);

    private static Vector2Int CellOf(Grid g, Vector2 p)
    {
        Vector2 q = (p - g.area.min) / Cell;
        return new Vector2Int(Mathf.Clamp((int)q.x, 0, g.w - 1), Mathf.Clamp((int)q.y, 0, g.h - 1));
    }

    /// <summary>Nearest free cell to c (the goal or start may touch a station).</summary>
    private static bool Walkable(Grid g, int i, bool crawl) => g.free[i] || (crawl && g.crawl[i]);

    private static Vector2Int NearestFree(Grid g, Vector2Int c, bool crawl)
    {
        if (Walkable(g, c.y * g.w + c.x, crawl)) return c;
        for (int r = 1; r < 12; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int x = c.x + dx, y = c.y + dy;
                    if (x < 0 || y < 0 || x >= g.w || y >= g.h) continue;
                    if (Walkable(g, y * g.w + x, crawl)) return new Vector2Int(x, y);
                }
        return c;
    }

    private static readonly Vector2Int[] Dirs =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    private static void Find(Vector2 from, Vector2 to, List<Vector2> result, bool crawl)
    {
        result.Clear();
        var room = RoomManager.RoomOf(from);
        var g = GridOf(room);
        var s = NearestFree(g, CellOf(g, from), crawl);
        var t = NearestFree(g, CellOf(g, to), crawl);
        int n = g.w * g.h, start = s.y * g.w + s.x, goal = t.y * g.w + t.x;
        var cost = new float[n];
        var prev = new int[n];
        for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; prev[i] = -1; }
        var open = new Heap();
        cost[start] = 0f;
        open.Push(start, 0f);
        while (open.Count > 0)
        {
            int cur = open.Pop();
            if (cur == goal) break;
            int cx = cur % g.w, cy = cur / g.w;
            for (int d = 0; d < Dirs.Length; d++)
            {
                int x = cx + Dirs[d].x, y = cy + Dirs[d].y;
                if (x < 0 || y < 0 || x >= g.w || y >= g.h) continue;
                int ni = y * g.w + x;
                if (!Walkable(g, ni, crawl)) continue;
                // no cutting corners between two blocked cells
                if (d >= 4 && (!Walkable(g, cy * g.w + x, crawl) || !Walkable(g, y * g.w + cx, crawl))) continue;
                float c = cost[cur] + (d >= 4 ? 1.414f : 1f) + (g.free[ni] ? 0f : CrawlCost);
                if (c >= cost[ni]) continue;
                cost[ni] = c;
                prev[ni] = cur;
                open.Push(ni, c + Vector2Int.Distance(new Vector2Int(x, y), t));
            }
        }
        if (prev[goal] < 0 && goal != start) return; // unreachable
        for (int i = goal; i >= 0 && i != start; i = prev[i]) result.Add(CellPos(g, i % g.w, i / g.w));
        result.Reverse();
        if (Free(to, crawl)) result.Add(to); // else stop at the free spot next to it (a cloth on a table, ...)
    }

    /// <summary>
    /// How far a player really walks from a to b in one room: the A* path around stations, rails and walls,
    /// pulled straight wherever the way is clear (like a player heads for the farthest point in sight).
    /// Straight distance when no path is found. Used by the pacing model and the day plan.
    /// </summary>
    public static float PathLength(Vector2 a, Vector2 b)
    {
        if (Clear(a, b)) return Vector2.Distance(a, b);
        var pts = new List<Vector2>();
        Find(a, b, pts, false);
        if (pts.Count == 0) return Vector2.Distance(a, b);
        if (pts[pts.Count - 1] != b) pts.Add(b);
        float len = 0f;
        Vector2 at = a;
        int i = 0;
        while (i < pts.Count)
        {
            // the farthest path point in plain sight from here
            int far = i;
            for (int j = Mathf.Min(pts.Count - 1, i + 24); j > i; j--)
                if (Clear(at, pts[j])) { far = j; break; }
            len += Vector2.Distance(at, pts[far]);
            at = pts[far];
            i = far + 1;
        }
        return len;
    }

    /// <summary>Tiny binary min-heap of (cell, priority).</summary>
    private class Heap
    {
        private readonly List<(int i, float p)> a = new List<(int, float)>();
        public int Count => a.Count;

        public void Push(int i, float p)
        {
            a.Add((i, p));
            int k = a.Count - 1;
            while (k > 0)
            {
                int up = (k - 1) / 2;
                if (a[up].p <= a[k].p) break;
                (a[up], a[k]) = (a[k], a[up]);
                k = up;
            }
        }

        public int Pop()
        {
            int top = a[0].i;
            a[0] = a[a.Count - 1];
            a.RemoveAt(a.Count - 1);
            int k = 0;
            while (true)
            {
                int l = k * 2 + 1, r = l + 1, m = k;
                if (l < a.Count && a[l].p < a[m].p) m = l;
                if (r < a.Count && a[r].p < a[m].p) m = r;
                if (m == k) break;
                (a[m], a[k]) = (a[k], a[m]);
                k = m;
            }
            return top;
        }
    }
}

/// <summary>Marks a queue rope line: a kid can duck under it (see NavPath); nobody else can pass.</summary>
public class CrawlUnder : MonoBehaviour
{
    /// <summary>x of the middle of each gap between two posts (where a kid ducks through).</summary>
    public readonly List<float> gaps = new List<float>();

    public float NearestGap(float x)
    {
        float best = x, d = float.MaxValue;
        foreach (var g in gaps) if (Mathf.Abs(g - x) < d) { d = Mathf.Abs(g - x); best = g; }
        return best;
    }
}
