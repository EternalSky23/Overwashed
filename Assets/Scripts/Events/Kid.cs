using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 小孩搗亂: smears ONE cloth that is not inside a machine, then runs out through the street entrance.
/// The cloth goes back to the first step of its procedure. Its round:
///   1. coming in, it looks at the front desk (the Drop-off counter and the shelf behind it): a cloth there -> smear it;
///   2. otherwise it goes into the workshop and looks at the rack, Fix Bench, Pack station and
///      every table, one after another, always the nearest one it hasn't looked at yet: a cloth there -> smear it;
///   3. nothing anywhere: back to the front desk for one more look; still nothing -> it leaves.
/// Press Space near the kid (or click it) to shoo them away.
/// The kid walks around stations (NavPath) but crawls under the low rails between the counters: slowly and ducked,
/// so that is a good moment to catch them.
/// </summary>
public class Kid : MonoBehaviour
{
    private static readonly List<Kid> All = new List<Kid>();

    [SerializeField] private float speed = 5.2f;     // as fast as the boss (set from playerSpeed in Awake)
    [SerializeField] private float fleeSpeed = 5.2f;
    /// <summary>Safety net: leaves after this long whatever happens.</summary>
    [SerializeField] private float giveUpTime = 120f;
    /// <summary>Stands at a station this long, looking for a cloth.</summary>
    private const float LookTime = 0.5f;
    private const float HangerLookTime = 0.35f;
    /// <summary>At the drying rack: the hangers in the order it checks them (from the end nearer to it), and which one.</summary>
    private readonly List<int> hangers = new List<int>();
    private int hangerAt = -1;

    private enum Mode { FrontFirst, Tour, FrontLast, Smear, Fleeing }

    private Mode mode = Mode.FrontFirst;
    /// <summary>Where to go on when the cloth it was after is gone (taken by the player).</summary>
    private Mode resumeMode;
    private Vector2 door;
    private List<Station> stations;
    private ClothBase targetCloth;
    /// <summary>Workshop stations not looked at yet, and the one it is going to now.</summary>
    private readonly List<Station> toVisit = new List<Station>();
    private Station visiting;
    private float lookTimer;
    private bool walked;
    private float lifeTime;

    /// <summary>For the tests: the stations looked at, in order.</summary>
    public readonly List<Station> Visited = new List<Station>();
    public bool HasLeftForGood => mode == Mode.Fleeing;
    private SpriteRenderer sr;
    private float anim;
    private CharacterAnimator animator;
    private Vector2 lastMove = Vector2.down;

    /// <summary>A kid in the shop up to mischief (not running off yet) - the event card shows it.</summary>
    public static bool AnyMischief { get { foreach (var k in All) if (k != null && k.mode != Mode.Fleeing) return true; return false; } }

    /// <summary>A kid up to mischief (not running off) in that room.</summary>
    public static bool AnyIn(Room room)
    {
        foreach (var k in All)
            if (k != null && k.mode != Mode.Fleeing && RoomManager.RoomOf(k.transform.position) == room) return true;
        return false;
    }

    public static Kid FindNear(Vector2 pos, float radius)
    {
        foreach (var k in All)
        {
            if (k != null && k.mode != Mode.Fleeing && Vector2.Distance(pos, k.transform.position) <= radius) return k;
        }
        return null;
    }

    public void Init(Vector2 doorPos, List<Station> allStations)
    {
        door = doorPos;
        stations = allStations;
        // the kid can be anywhere: tell the player which room
        HUD.Toast(RoomManager.Instance != null && RoomManager.Instance.Current != Room.Front
            ? "A kid ran into the FRONT DESK! Go shoo them away!" : "A kid ran into the shop! Shoo them away (Space / click)!", HUD.Warn);
    }

    private void Awake()
    {
        All.Add(this);
        if (GameData.Balance != null) speed = fleeSpeed = GameData.Balance.playerSpeed; // as fast as the boss
        // the picture is a child, so ducking can squash it down to the floor (feet stay put)
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);
        sr = body.gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("kid");
        sr.sortingOrder = 11;
        Crowd.Register(gameObject);
        animator = CharacterAnimator.TryAttach(sr, "Kid", 24f);
        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.4f;
        WorldText.Create(transform, new Vector2(0f, 0.6f), "!", 0.4f, HUD.Bad, 32);
        Fx.AddShadow(transform, new Vector2(0f, -0.45f), 0.6f, 9);
    }

    private void OnDestroy()
    {
        All.Remove(this);
    }

    private void Update()
    {
        if (FocusTime.Active) return; // frozen mid-step
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning) return;

        lifeTime += Time.deltaTime;
        anim += Time.deltaTime * 16f;
        if (animator != null) animator.Set(lastMove, walked);
        walked = false;
        UpdateDuck();

        if (mode == Mode.Fleeing)
        {
            // out through the street entrance, then gone
            Vector2 exit = RoomManager.Street;
            WalkTo(exit, fleeSpeed);
            if (Vector2.Distance(transform.position, exit) < 0.2f) Destroy(gameObject);
            return;
        }
        if (lifeTime > giveUpTime) { mode = Mode.Fleeing; return; }

        Vector2 pos = transform.position;
        switch (mode)
        {
            case Mode.FrontFirst:
            case Mode.FrontLast:
                // look over the front desk (coming back from the workshop: once it is in there)
                if (RoomManager.RoomOf(pos) != Room.Front) { WalkTo(RoomManager.FrontArrive, speed); break; }
                var front = NearestCloth(st => RoomManager.RoomOf(st.transform.position) == Room.Front);
                if (front != null) GoSmear(front);
                else if (mode == Mode.FrontFirst) StartTour();
                else mode = Mode.Fleeing; // nothing anywhere: off it goes
                break;

            case Mode.Tour:
                if (visiting == null)
                {
                    visiting = NearestUnvisited(pos);
                    lookTimer = 0f;
                    hangerAt = -1;
                    if (visiting == null) { mode = Mode.FrontLast; break; } // looked everywhere: back to the front
                }
                if (visiting is DryingRackStation rack) { LookAlongRack(rack, pos); break; }
                if (!AtStation(visiting)) { WalkTo(LookSpot(visiting), speed); break; }
                lookTimer += Time.deltaTime; // stands there and looks
                if (lookTimer < LookTime) break;
                Visited.Add(visiting);
                toVisit.Remove(visiting);
                var here = visiting;
                visiting = null;
                var c = NearestCloth(st => st == here);
                if (c != null) GoSmear(c);
                break;

            case Mode.Smear:
                if (!IsValidTarget(targetCloth)) { mode = resumeMode; break; } // the player took it: carry on looking
                Vector2 tp = targetCloth.transform.position;
                WalkTo(tp, speed);
                if (CanReach(targetCloth))
                {
                    targetCloth.MakeDirty();
                    HUD.Toast($"The kid smeared the {targetCloth.DisplayName}! Remove the stain and start over.", HUD.Bad);
                    FloatingText.Spawn(tp + Vector2.up * 0.5f, "SPLAT!", new Color(0.6f, 0.4f, 0.2f));
                    mode = Mode.Fleeing; // only one cloth, then straight out
                }
                break;
        }
    }

    /// <summary>The drying rack is long: the kid walks along under it and looks at the hangers one by one, starting
    /// at the end nearer to it; the first cloth it finds there gets smeared.</summary>
    private void LookAlongRack(DryingRackStation rack, Vector2 pos)
    {
        if (hangerAt < 0)
        {
            hangers.Clear();
            for (int i = 0; i < rack.SlotTotal; i++) hangers.Add(i);
            // from the nearer end straight along, so it never zigzags back
            hangers.Sort((x1, x2) => rack.SlotWorld(x1).x.CompareTo(rack.SlotWorld(x2).x));
            if (hangers.Count > 1 && Mathf.Abs(rack.SlotWorld(hangers[hangers.Count - 1]).x - pos.x) < Mathf.Abs(rack.SlotWorld(hangers[0]).x - pos.x))
                hangers.Reverse();
            hangerAt = 0;
            lookTimer = 0f;
        }
        int h = hangers[hangerAt];
        var b = rack.Collider != null ? rack.Collider.bounds : new Bounds(rack.transform.position, Vector3.one);
        Vector2 spot = new Vector2(rack.SlotWorld(h).x, b.min.y - 0.25f);
        if (Vector2.Distance(pos, spot) > 0.12f) { WalkTo(spot, speed); return; }
        lastMove = Vector2.up; // looking up at the hanger
        lookTimer += Time.deltaTime;
        if (lookTimer < HangerLookTime) return;
        lookTimer = 0f;
        var c = rack.ClothIn(h);
        bool last = ++hangerAt >= hangers.Count;
        if (IsValidTarget(c) || last)
        {
            Visited.Add(rack);
            toVisit.Remove(rack);
            visiting = null;
            hangerAt = -1;
            if (IsValidTarget(c)) GoSmear(c);
        }
    }

    private void GoSmear(ClothBase c)
    {
        targetCloth = c;
        resumeMode = mode;
        mode = Mode.Smear;
    }

    private void StartTour()
    {
        toVisit.Clear();
        foreach (var st in stations)
            if (st != null && st.KidCanReach && RoomManager.RoomOf(st.transform.position) == Room.Back) toVisit.Add(st);
        visiting = null;
        mode = Mode.Tour;
    }

    /// <summary>The workshop station nearest to p that it hasn't looked at yet.</summary>
    private Station NearestUnvisited(Vector2 p)
    {
        toVisit.RemoveAll(st => st == null);
        Station best = null;
        float bd = float.MaxValue;
        // from the front desk the way into the workshop is its door: measure from where it will come in
        Vector2 from = RoomManager.RoomOf(p) == Room.Back ? p : RoomManager.BackArrive;
        foreach (var st in toVisit)
        {
            float d = Vector2.Distance(from, st.transform.position);
            if (d < bd) { bd = d; best = st; }
        }
        return best;
    }

    /// <summary>Standing right at the station (feet next to its edge).</summary>
    private bool AtStation(Station st)
    {
        if (st == null || st.Collider == null) return true;
        Vector2 feet = (Vector2)transform.position + Vector2.down * 0.15f;
        return Vector2.Distance(st.Collider.ClosestPoint(feet), feet) < 0.5f;
    }

    /// <summary>A free spot next to the station to look at it from: in front, at a side or behind, nearest first.</summary>
    private Vector2 LookSpot(Station st)
    {
        var b = st.Collider != null ? st.Collider.bounds : new Bounds(st.transform.position, Vector3.one);
        Vector2 pos = transform.position;
        Vector2[] spots =
        {
            new Vector2(b.center.x, b.min.y - 0.25f), new Vector2(b.min.x - 0.45f, b.center.y + 0.15f),
            new Vector2(b.max.x + 0.45f, b.center.y + 0.15f), new Vector2(b.center.x, b.max.y + 0.5f),
        };
        Vector2 best = st.transform.position;
        float bd = float.MaxValue;
        foreach (var s in spots)
        {
            if (!NavPath.Free(s, true)) continue;
            float d = Vector2.Distance(pos, s);
            if (d < bd) { bd = d; best = s; }
        }
        return best;
    }

    /// <summary>Close enough to smear it: next to the cloth, or standing right at the station it lies on (the kid
    /// walks around stations now, so it stops at the edge of a table instead of on top of it).</summary>
    private bool CanReach(ClothBase cloth)
    {
        Vector2 pos = transform.position;
        if (Vector2.Distance(pos, cloth.transform.position) < 0.7f) return true;
        var st = cloth.CurrentStation;
        if (st == null || st.Collider == null) return false;
        Vector2 feet = pos + Vector2.down * 0.15f;
        return Vector2.Distance(st.Collider.ClosestPoint(feet), feet) < 0.45f;
    }

    /// <summary>Walk to p; when p is in the other room, go through the door first. True when in p's room.</summary>
    private bool WalkTo(Vector2 p, float s)
    {
        Vector2 pos = transform.position;
        Vector2 goal = RoomManager.ViaRoomDoor(pos, p, out bool lane);
        if (lane)
        {
            // straight through the doorway between the rooms
            Vector2 next = Vector2.MoveTowards(pos, goal, s * Time.deltaTime);
            if (next != pos) { lastMove = next - pos; walked = true; }
            transform.position = next;
            return false;
        }
        MoveTowards(goal, s);
        return goal == p;
    }

    private readonly NavPath nav = new NavPath(true); // may crawl under the rails
    private Transform body;
    private float duck;
    private float crawlTime;
    /// <summary>Feet below the kid's position (the picture is squashed towards them).</summary>
    private const float FeetY = -0.45f;
    /// <summary>Starts ducking this far before the rail, so it ducks under it instead of bumping into it.</summary>
    private const float DuckAhead = 0.35f;

    /// <summary>Getting down on all fours near a rail: lower and wider, feet on the floor; while under it, a little
    /// crawling shuffle. Drawn behind the rail's bars meanwhile (Crowd).</summary>
    private void UpdateDuck()
    {
        Vector2 pos = transform.position;
        bool near = NavPath.UnderRail(pos, DuckAhead);
        bool under = NavPath.UnderRail(pos);
        duck = Mathf.MoveTowards(duck, near ? 1f : 0f, Time.deltaTime * 5f);
        Crowd.SetCrawling(gameObject, near && duck > 0.3f);

        float bounce = animator == null ? Mathf.Abs(Mathf.Sin(anim)) * 0.1f : 0f;
        float sy = (1f + bounce) * (1f - 0.45f * duck);
        float sx = 1f + 0.15f * duck;
        crawlTime = under ? crawlTime + Time.deltaTime : 0f;
        float rock = under ? Mathf.Sin(crawlTime * 11f) * 6f : 0f;   // hands and knees: rocking side to side
        float hop = under ? Mathf.Abs(Mathf.Sin(crawlTime * 11f)) * 0.03f : 0f;
        body.localScale = new Vector3(sx, sy, 1f);
        body.localPosition = new Vector3(0f, FeetY * (1f - sy) + hop, 0f);
        body.localRotation = Quaternion.Euler(0f, 0f, rock);
    }
    /// <summary>Crawling under a rail is slow.</summary>
    private const float CrawlSpeed = 0.35f;

    private void MoveTowards(Vector2 p, float s)
    {
        Vector2 pos = transform.position;
        Vector2 via = RoomManager.ViaEntrance(pos, p, out bool lane); // in and out through the door, not the wall
        Vector2 step = lane ? via : ThroughGap(pos, via, nav.Next(pos, via)); // around stations, under ropes
        if (NavPath.UnderRail(pos)) s *= CrawlSpeed;
        Vector2 next = Vector2.MoveTowards(pos, step, s * Time.deltaTime);
        if (!lane && !RoomManager.NearDoorway(next)) next = Crowd.Avoid(transform, next, p);
        if (next != pos) { lastMove = next - pos; walked = true; }
        if (animator == null && Mathf.Abs(next.x - pos.x) > 0.001f) sr.flipX = next.x < pos.x;
        transform.position = next;
    }

    /// <summary>Crossing a rope line: first line up with the middle of the gap between two posts, then duck
    /// straight through it (not past a post at an angle).</summary>
    private static Vector2 ThroughGap(Vector2 pos, Vector2 target, Vector2 step)
    {
        var rope = NavPath.RopeNear(pos, 0.8f);
        if (rope == null || rope.gaps.Count == 0) return step;
        float line = rope.transform.position.y + 0.15f;   // the kid's centre with its feet on the rope line
        float side = Mathf.Sign(pos.y - line);
        // just through a gap and still under the rope: keep going straight out before turning (not past a post)
        float justGx = rope.NearestGap(pos.x);
        if (NavPath.UnderRail(pos) && Mathf.Abs(pos.x - justGx) < 0.2f && Mathf.Sign(target.y - line) == side)
            return new Vector2(justGx, line + side * 0.8f);
        if (Mathf.Sign(step.y - line) == side && Mathf.Sign(target.y - line) == side) return step; // not crossing
        float gx = rope.NearestGap(pos.x);
        bool under = Mathf.Abs(pos.y - line) < 0.45f;
        if (!under && Mathf.Abs(pos.x - gx) > 0.06f) return new Vector2(gx, line + side * 0.7f); // line up first
        return new Vector2(gx, line - side * 0.8f);                                              // then straight through
    }

    private bool IsValidTarget(ClothBase c)
    {
        return c != null && !c.IsBroken && !c.IsStained && !c.AwaitingPickup && !c.ReturnBagged && c.CurrentStation != null && c.CurrentStation.KidCanReach;
    }

    /// <summary>The nearest cloth it could smear on the stations that pass 'where'.</summary>
    private ClothBase NearestCloth(System.Predicate<Station> where)
    {
        ClothBase best = null;
        float bestDist = float.MaxValue;
        foreach (var st in stations)
        {
            if (st == null || !st.KidCanReach || st.IsBlocked || !where(st)) continue;
            foreach (var c in st.ClothesHere())
            {
                if (!IsValidTarget(c)) continue;
                float d = Vector2.Distance(transform.position, c.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
        }
        return best;
    }

    public void Shoo()
    {
        if (mode == Mode.Fleeing) return;
        mode = Mode.Fleeing;
        HUD.Toast("Shooed the kid away!", HUD.Good);
        FloatingText.Spawn(transform.position + Vector3.up * 0.6f, "Go away!", HUD.Good);
    }
}
