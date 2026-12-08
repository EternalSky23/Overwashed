using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hired staff (TA feedback "金錢使用方式: 雇用員工"). Bought in the shop (B), paid a wage every 30 s.
///  - Runner : empties finished machines onto the workshop tables, and carries packed clothes
///             (finished, no defect) to the Pickup counter and hands them over.
///  - Folder : helps at the Fold table and the Stain Remover at half speed.
/// Assistants never fix mistakes and never put clothes INTO machines: the player keeps the decisions.
/// </summary>
public class Assistant : MonoBehaviour
{
    public enum Role { Runner, Folder }

    public Role Kind { get; private set; }
    private GameBootstrap game;
    private float speed = 3.4f;
    private SpriteRenderer sr;
    private CharacterAnimator anim;
    private Vector2 lastMove = Vector2.down;
    private WorldText label;

    // runner job
    private ClothBase carrying;
    private Station from;
    private Station to;
    private float think;

    public static Assistant Hire(Role role, GameBootstrap g, Vector2 at)
    {
        var go = new GameObject("Assistant_" + role);
        go.transform.position = at;
        var a = go.AddComponent<Assistant>();
        a.Kind = role;
        a.game = g;
        a.label.SetText(role == Role.Runner ? "Runner" : "Folder");
        a.anim = CharacterAnimator.TryAttach(a.sr, role == Role.Runner ? "Waiter" : "Baker", 24f);
        if (a.anim != null) a.sr.color = Color.white;
        Fx.Burst(at, new Color(0.6f, 0.9f, 1f), 12, 2.4f);
        return a;
    }

    private void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("assistant");
        sr.sortingOrder = 10;
        Crowd.Register(gameObject);
        // a body, so the player bumps into staff instead of walking through them
        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = 0.3f;
        col.offset = new Vector2(0f, -0.15f);
        Fx.AddShadow(transform, new Vector2(0f, -0.55f), 0.8f, 9);
        label = WorldText.Create(transform, new Vector2(0f, 0.75f), "", 0.22f, new Color(0.7f, 0.95f, 1f), 31);
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning) { Animate(false); return; }
        bool moving = Kind == Role.Runner ? RunnerUpdate() : FolderUpdate();
        Animate(moving);
    }

    private void Animate(bool moving)
    {
        if (anim != null) anim.Set(lastMove, moving);
    }

    // ---------------- Folder ----------------

    private bool FolderUpdate()
    {
        var fold = game.FoldTable;
        var stain = game.StainStation;
        HoldWorkStation target = fold.HasWork ? fold : stain.HasWork ? stain : null;
        Vector2 spot = target == null ? (Vector2)fold.transform.position + new Vector2(-1.2f, 0.9f)
            : (Vector2)target.transform.position + new Vector2(-1.15f, 0f);
        bool moving = WalkTo(spot);
        if (!moving && target != null)
        {
            target.AssistWork(Time.deltaTime * 0.5f);
            lastMove = Vector2.right;
        }
        return moving;
    }

    // ---------------- Runner ----------------

    private bool RunnerUpdate()
    {
        if (carrying == null && from == null)
        {
            think -= Time.deltaTime;
            if (think <= 0f)
            {
                think = 0.5f;
                FindJob();
            }
            if (from == null) return WalkTo(new Vector2(-6.5f, -2.6f)); // waits in the middle of the workshop
        }

        if (carrying == null)
        {
            // go and pick up
            bool moving = WalkTo(StandPoint(from));
            if (moving) return true;
            ClothBase c = null;
            if (from is MachineStation m) c = m.NpcTakeFinished();
            else
            {
                foreach (var cl in from.ClothesHere())
                {
                    if (cl.IsFinished && !cl.NeedsRepair && cl.Order != null) { c = cl; break; }
                }
                if (c != null) c = from.NpcTake(c) as ClothBase;
            }
            from = null;
            if (c == null) { to = null; return false; }
            carrying = c;
            c.AttachTo(transform, 12);
            c.transform.localPosition = new Vector3(0.3f, 0f, 0f);
            c.transform.localScale = Vector3.one * ClothBase.Size;
            if (to == null || (!(to is CounterStation) && !to.HasFreeSlot())) to = FreeTable();
            return false;
        }

        if (carrying == null) return false;
        if ((carrying as Object) == null) { carrying = null; to = null; return false; }

        // order gone while carrying: the cloth is useless now
        if (carrying.IsBroken) to = game.Trash;
        if (to == null) to = FreeTable();
        if (to == null) return false; // wait until a table is free

        bool walking = WalkTo(StandPoint(to));
        if (walking) return true;

        var c2 = carrying;
        carrying = null;
        if (to is TrashStation)
        {
            Destroy(c2.gameObject);
        }
        else if (to is CounterStation counter)
        {
            if (c2.IsFinished && !c2.NeedsRepair && c2.Order != null && OrderManager.Instance != null)
            {
                if (!OrderManager.Instance.CanDeliver(c2)) { carrying = c2; return true; } // counter full: wait

                c2.transform.SetParent(null);
                OrderManager.Instance.Deliver(c2, counter.transform.position);
            }
            else if (!counter.ForcePlace(c2)) carrying = c2;
        }
        else if (!to.ForcePlace(c2))
        {
            carrying = c2; // table got full meanwhile
            to = FreeTable();
            return false;
        }
        to = null;
        return false;
    }

    private void FindJob()
    {
        // 1. packed clothes waiting in the workshop -> hand them over at the Pickup counter
        foreach (var st in game.Stations)
        {
            if (st == null || st.Room != Room.Back || st is MachineStation) continue;
            foreach (var c in st.ClothesHere())
            {
                if (c.IsFinished && !c.NeedsRepair && c.Order != null && !c.Order.Closed)
                {
                    from = st;
                    to = game.PickupCounter;
                    return;
                }
            }
        }
        // 2. finished machines -> table
        var table = FreeTable();
        if (table == null) return;
        foreach (var st in game.Stations)
        {
            if (st is MachineStation m && m.HasFinishedCloth && !m.IsJammed)
            {
                from = m;
                to = table;
                return;
            }
        }
    }

    private Station FreeTable()
    {
        Station best = null;
        float bestD = float.MaxValue;
        foreach (var t in game.Tables)
        {
            if (t == null || t.Room != Room.Back || !t.HasFreeSlot()) continue;
            float d = Vector2.Distance(transform.position, t.transform.position);
            if (d < bestD) { bestD = d; best = t; }
        }
        return best;
    }

    private Vector2 StandPoint(Station st)
    {
        Vector2 p = st.transform.position;
        var size = st.Collider != null ? st.Collider.size : Vector2.one;
        // stand below the station (machines are against the wall)
        return p + new Vector2(0f, -size.y * 0.5f - 0.45f);
    }

    /// <summary>Walk to p, using the door when p is in the other room. Returns true while moving.</summary>
    private bool WalkTo(Vector2 p)
    {
        var here = RoomManager.RoomOf(transform.position);
        Vector2 goal = RoomManager.RoomOf(p) == here ? p : RoomManager.DoorOf(here);
        Vector2 pos = transform.position;
        if (Vector2.Distance(pos, goal) < 0.06f)
        {
            if (goal != p)
            {
                transform.position = RoomManager.ArriveOf(RoomManager.Other(here));
                return true;
            }
            return false;
        }
        Vector2 next = Vector2.MoveTowards(pos, goal, speed * PuddleStation.SpeedAt(pos) * Time.deltaTime);
        next = Crowd.Avoid(transform, next, goal);
        lastMove = next - pos;
        if (anim == null && Mathf.Abs(lastMove.x) > 0.001f) sr.flipX = lastMove.x < 0f;
        transform.position = next;
        return true;
    }
}
