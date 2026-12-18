using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Top-down player (the shop owner). One player, or two on one keyboard:
/// - one player: WASD / arrow keys move, Space interacts, E / left mouse works.
/// - two players: P1 = WASD, Space, E (and the mouse); P2 = IJKL (or the arrow keys), U (or Right Shift) interacts,
///   O (or Enter) works.
/// Space: interact (pick up / put down / use kit / deliver / shoo kid) with the station in front
/// E or Left Mouse: work (scrub, remove stain, iron, fold). Mouse also clicks stations within reach.
/// </summary>
public class PlayerController : MonoBehaviour
{
    /// <summary>Player 1 (the only one in a one-player game).</summary>
    public static PlayerController Instance { get; private set; }
    /// <summary>Every player in the shop (P1 first).</summary>
    public static readonly List<PlayerController> All = new List<PlayerController>();
    /// <summary>The player whose action a station is handling right now (null outside one: stations then use the
    /// player looking at them, or P1).</summary>
    public static PlayerController Acting { get; private set; }

    /// <summary>0 = P1, 1 = P2.</summary>
    public int Index { get; private set; }
    /// <summary>"P1" / "P2".</summary>
    public string Label => $"P{Index + 1}";
    /// <summary>Colour of the player's name tag (and their card frame).</summary>
    public Color TagColor => Index == 0 ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.55f, 0.45f);

    private static int spawnIndex;

    /// <summary>A player at pos: index 0 = P1, 1 = P2 (a different character, its own keys).</summary>
    public static PlayerController Spawn(int index, Vector2 pos)
    {
        spawnIndex = index;
        var go = new GameObject(index == 0 ? "Player" : "Player" + (index + 1));
        go.transform.position = pos;
        var p = go.AddComponent<PlayerController>();
        spawnIndex = 0;
        return p;
    }

    /// <summary>The player holding this item (null = nobody).</summary>
    public static PlayerController HolderOf(IHoldable item)
    {
        if (item == null) return null;
        foreach (var p in All) if (p != null && p.Held == item) return p;
        return null;
    }

    /// <summary>Someone (any player) is in this room.</summary>
    public static bool AnyIn(Room room)
    {
        foreach (var p in All) if (p != null && RoomManager.RoomOf(p.transform.position) == room) return true;
        return false;
    }

    /// <summary>Two players on one keyboard.</summary>
    public static bool TwoPlayers => All.Count > 1;

    [SerializeField] private float moveSpeed = 5.2f;
    [SerializeField] private float reach = 0.75f;
    [SerializeField] private float mouseReach = 1.3f;

    public IHoldable Held { get; private set; }
    public bool IsHolding => Held != null && (Held as Object) != null;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private HandCarry hands;
    private Vector2 moveInput;
    /// <summary>Tests / screenshots: walk this way instead of reading the keyboard.</summary>
    public static Vector2? ScriptedMove;
    private Vector2 facing = Vector2.down;

    private Station target;
    private Station workTarget;
    private bool workByMouse;
    private float walkAnim;
    private CharacterAnimator anim;

    /// <summary>Townsfolk sheet used for the player when the third-party art is present.</summary>
    public static string CharacterName = "Mailman";
    /// <summary>Player 2's character.</summary>
    public static string CharacterName2 = "Woman";

    private WorldText nameTag;

    private void Awake()
    {
        Index = spawnIndex;
        if (Index == 0) Instance = this;
        All.Add(this);
        All.Sort((a, b) => a.Index.CompareTo(b.Index));
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("player");
        sr.sortingOrder = 10;
        anim = CharacterAnimator.TryAttach(sr, Index == 0 ? CharacterName : CharacterName2, 24f);
        if (anim == null && Index > 0) sr.color = new Color(1f, 0.8f, 0.75f); // no character art: tint P2
        Crowd.Register(gameObject);
        GuideArrows.Attach(this);

        rb = gameObject.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = 0.32f;
        col.offset = new Vector2(0f, -0.15f);

        hands = HandCarry.Attach(gameObject, anim != null ? anim.SkinColor() : new Color(0.96f, 0.78f, 0.62f), anim);
        Fx.AddShadow(transform, new Vector2(0f, -0.55f), 0.85f, 9);
        moveSpeed = GameData.Balance.playerSpeed;
    }

    /// <summary>Move instantly (door transitions).</summary>
    public void Teleport(Vector2 p)
    {
        EndWork();
        rb.position = p;
        rb.velocity = Vector2.zero;
        transform.position = p;
    }

    /// <summary>Speed multiplier (1 = normal).</summary>
    public float SpeedMultiplier => FocusTime.PlayerSpeed; // slow while time stands still
    /// <summary>Tests: press Space with no station in front (shoo a kid / pick something up from the floor).</summary>
    public void DebugInteract() => DoInteract(null, true);
    public void DebugInteractAt(Station st) => DoInteract(st, true);

    /// <summary>Tests: give the player a push (as if they were walking that way).</summary>
    public void DebugPush(Vector2 v) { if (rb != null) rb.velocity = v; }
    public float DebugSpeed => rb != null ? rb.velocity.magnitude : 0f;

    /// <summary>Sliding on foam right now.</summary>
    public bool Slipping { get; private set; }
    private float slideFx, wetShoes;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        All.Remove(this);
        if (Acting == this) Acting = null;
    }

    // ---------------- Keys ----------------

    /// <summary>Tests / screenshots: walk this way instead of reading the keyboard (per player).</summary>
    public Vector2? ScriptedInput;

    private static bool Any(params KeyCode[] keys)
    {
        foreach (var k in keys) if (Input.GetKey(k)) return true;
        return false;
    }

    private static bool AnyDown(params KeyCode[] keys)
    {
        foreach (var k in keys) if (Input.GetKeyDown(k)) return true;
        return false;
    }

    private Vector2 ReadMove()
    {
        if (Index == 0 && ScriptedMove.HasValue) return ScriptedMove.Value;
        if (ScriptedInput.HasValue) return ScriptedInput.Value;
        if (!TwoPlayers) return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        float x, y;
        if (Index == 0)
        {
            x = (Any(KeyCode.D) ? 1f : 0f) - (Any(KeyCode.A) ? 1f : 0f);
            y = (Any(KeyCode.W) ? 1f : 0f) - (Any(KeyCode.S) ? 1f : 0f);
        }
        else
        {
            x = (Any(KeyCode.L, KeyCode.RightArrow) ? 1f : 0f) - (Any(KeyCode.J, KeyCode.LeftArrow) ? 1f : 0f);
            y = (Any(KeyCode.I, KeyCode.UpArrow) ? 1f : 0f) - (Any(KeyCode.K, KeyCode.DownArrow) ? 1f : 0f);
        }
        return new Vector2(x, y);
    }

    private bool InteractDown => Index == 0 ? Input.GetKeyDown(KeyCode.Space) : AnyDown(KeyCode.U, KeyCode.RightShift);
    private bool WorkDown => Index == 0 ? Input.GetKeyDown(KeyCode.E) : AnyDown(KeyCode.O, KeyCode.Return, KeyCode.KeypadEnter);
    private bool WorkHeld => Index == 0 ? Input.GetKey(KeyCode.E) : Any(KeyCode.O, KeyCode.Return, KeyCode.KeypadEnter);
    /// <summary>The mouse belongs to P1.</summary>
    private bool UsesMouse => Index == 0;

    /// <summary>What this player's keys are, for hints ("Space" / "U").</summary>
    public string InteractKey => Index == 0 ? "Space" : "U";
    public string WorkKey => Index == 0 ? "E" : "O";

    private bool CanAct => GameManager.Instance != null && GameManager.Instance.IsRunning && Time.timeScale > 0f;

    private void Update()
    {
        if (!CanAct)
        {
            moveInput = Vector2.zero;
            EndWork();
            return;
        }

        Acting = this;
        moveInput = LavenderHaze.Apply(ReadMove()); // reversed while the lavender haze lasts
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
        if (moveInput.sqrMagnitude > 0.01f)
        {
            facing = moveInput.normalized;
            if (anim == null && Mathf.Abs(moveInput.x) > 0.01f) sr.flipX = moveInput.x < 0f;
            walkAnim += Time.deltaTime * 14f;
        }
        else
        {
            walkAnim = 0f;
        }
        // tiny bounce while walking
        if (anim != null) anim.Set(facing, moveInput.sqrMagnitude > 0.01f);
        else sr.transform.localScale = new Vector3(1f, 1f + Mathf.Abs(Mathf.Sin(walkAnim)) * 0.06f, 1f);

        UpdateHand();
        UpdateTarget();

        UpdateNameTag();

        // ---- Space: interact ----
        if (InteractDown)
        {
            DoInteract(target, true);
        }

        // ---- E: work ----
        if (WorkDown)
        {
            if (CanSpray(target)) BeginWork(target, false);
            else if (target != null && target.IsBlocked) BlockedByFire(target);
            else if (target != null && target.WantsWork(this)) BeginWork(target, false);
            else if (target != null) target.WorkPress(this); // gives feedback (e.g. "no stain")
            else HUD.Toast("Nothing to work on here.", HUD.Info);
        }

        // ---- Mouse ----
        if (UsesMouse && Input.GetMouseButtonDown(0) && !IsPointerOverUI())
        {
            HandleMouseClick();
        }

        // ---- Holding work ----
        if (workTarget != null)
        {
            bool held = workByMouse ? Input.GetMouseButton(0) : WorkHeld;
            bool stillInRange = workByMouse ? InReach(workTarget, mouseReach)
                              : workTarget == target;
            if (!held || !stillInRange || (spraying && !CanSpray(workTarget)))
            {
                EndWork();
            }
            else if (spraying)
            {
                // facing up or sideways the spray comes out from behind the head (drawn behind the boss, so the
                // head hides where it starts); facing the camera (down) it starts in front of the body
                bool away = facing.y > -0.3f;
                Vector2 nozzle = (Vector2)transform.position + (away ? Vector2.up * 0.3f : facing * 0.4f + Vector2.up * 0.1f);
                var group = GetComponent<UnityEngine.Rendering.SortingGroup>();
                int order = away && group != null ? group.sortingOrder - 1 : 45;
                workTarget.Fire.Spray(Time.deltaTime, nozzle, order);
            }
            else
            {
                workTarget.WorkHold(this, Time.deltaTime);
            }
        }
        Acting = null;
    }

    private void FixedUpdate()
    {
        Vector2 want = (moveInput + DoorAssist()) * moveSpeed * SpeedMultiplier;
        // on foam: slide like on ice - a bit faster, but slow to turn and slow to stop
        float slip = FoamBurst.SlipAt(rb.position);
        if (slip > 0f) wetShoes = GameData.Balance.foamWetShoes;
        else wetShoes -= Time.fixedDeltaTime; // wet shoes: still slippery for a moment after stepping off
        Slipping = slip > 0f || wetShoes > 0f;
        if (Slipping)
        {
            // ice physics: the keys only push, they don't set the speed. Holding a key keeps speeding up towards a
            // high top speed, the old momentum fades very slowly (wide drifting turns), and the feet skid from side
            // to side - slippery even while a key is held
            var b = GameData.Balance;
            float dt = Time.fixedDeltaTime;
            var v = rb.velocity;
            v += want.normalized * Mathf.Min(1f, want.magnitude / Mathf.Max(0.01f, moveSpeed)) * moveSpeed * b.foamPush * dt;
            v *= Mathf.Max(0f, 1f - b.foamDrag * dt);
            float speed = v.magnitude;
            if (speed > 0.3f)
            {
                var side = new Vector2(-v.y, v.x) / speed;
                v += side * Mathf.Sin(Time.time * 6.5f + Index * 2f) * b.foamWobble * speed * dt;
            }
            float cap = moveSpeed * b.foamSpeed * SpeedMultiplier;
            if (v.magnitude > cap) v = v.normalized * cap;
            rb.velocity = v;
            slideFx -= Time.fixedDeltaTime;
            if (slideFx <= 0f && rb.velocity.sqrMagnitude > 1f)
            {
                slideFx = 0.12f;
                Fx.Burst(rb.position + new Vector2(0f, -0.3f), new Color(0.9f, 0.97f, 1f), 2, 0.8f);
            }
        }
        else rb.velocity = want;
    }

    /// <summary>
    /// Walking up or down near the opening between the rooms: drift towards its middle, so you don't snag on the
    /// corner of the wall beside it (or end up half behind a door post).
    /// </summary>
    private Vector2 DoorAssist()
    {
        Vector2 p = rb.position;
        float dx = RoomManager.FrontDoor.x - p.x;
        if (Mathf.Abs(moveInput.y) < 0.3f || Mathf.Abs(dx) > 1.4f) return Vector2.zero;
        if (p.y < RoomManager.FrontDoor.y - 1.0f || p.y > RoomManager.BackDoor.y + 0.5f) return Vector2.zero;
        if (Mathf.Abs(dx) < 0.03f) return Vector2.zero;
        return new Vector2(Mathf.Clamp(dx * 5f, -1f, 1f) * Mathf.Abs(moveInput.y), 0f);
    }

    // ---------------- Holding ----------------

    public void Hold(IHoldable item)
    {
        if (item == null) return;
        Held = item;
        item.CurrentStation = null;
        item.AttachTo(transform, 12);
        var r = item.gameObject.GetComponent<SpriteRenderer>();
        hands.Carry(item.transform, item is ClothBase c ? (System.Action<int>)c.SetSorting : o => { if (r != null) r.sortingOrder = o; }, item is ClothBase ? ClothBase.Size : 0.5f);
        AudioManager.Play(item is UpgradeKit ? AudioManager.Sfx.Kit : AudioManager.Sfx.Pickup, 0.8f, 1.2f, 0.08f);
    }

    public IHoldable Release()
    {
        var item = Held;
        if (item != null) AudioManager.Play(AudioManager.Sfx.PutDown, 0.8f, 1.2f, 0.08f);
        Held = null;
        hands.Drop();
        if (item is ClothBase) item.transform.localScale = Vector3.one * ClothBase.Size;
        return item;
    }

    /// <summary>Two players: "P1" / "P2" over the head in the player's colour.</summary>
    private void UpdateNameTag()
    {
        if (!TwoPlayers)
        {
            if (nameTag != null) nameTag.SetText("");
            return;
        }
        if (nameTag == null) nameTag = WorldText.Create(transform, new Vector2(0f, 1.05f), "", 0.3f, TagColor, 33);
        nameTag.SetText(Label);
    }

    /// <summary>Held item sits in both hands in front of the body (same carry pose as the customers).</summary>
    private void UpdateHand()
    {
        hands.Tick(facing, moveInput.sqrMagnitude > 0.01f);
    }

    // ---------------- Targeting ----------------

    /// <summary>Turn the player (debug tools / screenshots).</summary>
    public void Face(Vector2 dir) { if (dir.sqrMagnitude > 0f) facing = dir.normalized; }

    /// <summary>Point just in front of the player (what Space acts on).</summary>
    public Vector2 Probe => (Vector2)transform.position + facing * 0.55f;

    private void UpdateTarget()
    {
        Vector2 probe = Probe;
        var hits = Physics2D.OverlapCircleAll(probe, reach);
        Station best = null;
        float bestDist = float.MaxValue;
        foreach (var h in hits)
        {
            var st = h.GetComponent<Station>();
            if (st == null) continue;
            float d = Vector2.Distance(probe, h.ClosestPoint(probe));
            if (d < bestDist)
            {
                bestDist = d;
                best = st;
            }
        }

        if (best != target)
        {
            if (target != null) target.SetHighlight(this, false);
            target = best;
            if (target != null) target.SetHighlight(this, true);
        }
    }

    private bool InReach(Station st, float distance)
    {
        if (st == null || st.Collider == null) return false;
        Vector2 p = transform.position;
        return Vector2.Distance(p, st.Collider.ClosestPoint(p)) <= distance;
    }

    // ---------------- Actions ----------------

    private void DoInteract(Station st, bool fromKeyboard)
    {
        // 1. shoo a kid nearby
        var kid = Kid.FindNear(transform.position, 1.4f);
        if (kid != null && fromKeyboard)
        {
            kid.Shoo();
            return;
        }

        // 2. pick up an upgrade kit lying on the floor
        if (!IsHolding && fromKeyboard)
        {
            var kit = RandomEventManager.Instance != null ? RandomEventManager.Instance.FindFloorKit(transform.position, 1.0f) : null;
            if (kit != null)
            {
                RandomEventManager.Instance.PickUpKit(kit);
                Hold(kit);
                HUD.Toast("Picked up an upgrade kit! Use it on a machine (Space).", HUD.Good);
                return;
            }
        }

        // 3. pick up a cloth lying on the floor (shot out of an overclocked machine)
        if (!IsHolding)
        {
            var fc = FloorCloth.FindNear(transform.position, 1.0f);
            if (fc != null)
            {
                FloorCloth.PickedUp(fc);
                Hold(fc);
                return;
            }
        }

        if (st != null && BlockedByFire(st)) return;
        // static cling: with free hands, the first cloth stuck to you goes in
        if (st != null && !IsHolding && StaticCling.FeedFirst(this))
        {
            st.Interact(this);
            return;
        }
        if (st != null) st.Interact(this);
    }

    /// <summary>A station on fire / cooling down can't be used: say what to do instead. True when it was.</summary>
    private bool BlockedByFire(Station st)
    {
        if (st.IsBurning)
        {
            HUD.Toast(Held is FireExtinguisher ? "Hold E (or the mouse) to spray the fire!"
                                               : "FIRE! Grab the extinguisher on the left wall, then hold E at the fire.", HUD.Bad);
            return true;
        }
        if (st.IsCooling)
        {
            HUD.Toast($"The {st.Title} is still too hot - usable again in {Mathf.CeilToInt(st.CoolLeft)}s.", HUD.Warn);
            return true;
        }
        return false;
    }

    /// <summary>E / mouse on a burning station with the extinguisher: spray it.</summary>
    private bool CanSpray(Station st) => st != null && st.IsBurning && Held is FireExtinguisher;

    private void HandleMouseClick()
    {
        Vector2 world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        var floorCloth = FloorCloth.FindNear(world, 0.5f);
        if (floorCloth != null)
        {
            if (IsHolding) HUD.Toast("Your hands are full.", HUD.Warn);
            else if (Vector2.Distance(transform.position, floorCloth.transform.position) <= mouseReach + 0.4f)
            {
                FloorCloth.PickedUp(floorCloth);
                Hold(floorCloth);
            }
            else HUD.Toast("Too far away.", HUD.Warn);
            return;
        }
        var hits = Physics2D.OverlapPointAll(world);
        foreach (var h in hits)
        {
            var kid = h.GetComponent<Kid>();
            if (kid != null)
            {
                if (Vector2.Distance(transform.position, kid.transform.position) <= 3f) kid.Shoo();
                else HUD.Toast("Get closer to shoo the kid!", HUD.Warn);
                return;
            }

            var kit = h.GetComponent<UpgradeKit>();
            if (kit != null && kit.OnFloor)
            {
                if (IsHolding) HUD.Toast("Your hands are full.", HUD.Warn);
                else if (Vector2.Distance(transform.position, kit.transform.position) <= mouseReach + 0.4f)
                {
                    RandomEventManager.Instance.PickUpKit(kit);
                    Hold(kit);
                }
                else HUD.Toast("Too far away.", HUD.Warn);
                return;
            }
        }

        foreach (var h in hits)
        {
            var st = h.GetComponent<Station>();
            if (st == null) continue;
            if (!InReach(st, mouseReach))
            {
                HUD.Toast("Too far away - walk closer.", HUD.Warn);
                return;
            }
            if (CanSpray(st)) { BeginWork(st, true); return; }
            if (BlockedByFire(st)) return;
            if (st.WantsWork(this)) BeginWork(st, true);
            else st.Interact(this);
            return;
        }
    }

    private bool spraying;

    private void BeginWork(Station st, bool byMouse)
    {
        EndWork();
        workTarget = st;
        workByMouse = byMouse;
        spraying = CanSpray(st);
        if (!spraying) st.WorkPress(this);
    }

    private void EndWork()
    {
        if (workTarget != null)
        {
            var w = workTarget;
            workTarget = null;
            if (!spraying) w.WorkRelease(this);
            spraying = false;
        }
    }

    /// <summary>Tests / screenshots: this player presses Space at a station (as if looking at it).</summary>
    public void Use(Station st)
    {
        var before = Acting;
        Acting = this;
        DoInteract(st, true);
        Acting = before;
    }

    /// <summary>Tests: the station this player is looking at.</summary>
    public Station Target => target;

    /// <summary>Tests: is the player spraying a fire right now?</summary>
    public bool IsSpraying => spraying && workTarget != null;

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
