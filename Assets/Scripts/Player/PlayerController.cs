using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Top-down player (the shop owner). One player, or two on one keyboard:
/// - one player: WASD / arrow keys move, Space interacts, E / left mouse works.
/// - two players: P1 = WASD, Space, E (and the mouse); P2 = the arrow keys, Right Ctrl interacts,
///   Right Shift works, Enter opens the order list (and the event cards).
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
        foreach (var p in All) if (p != null && p.carried.Contains(item) && p.Owns(item)) return p;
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

    public const int BasketCapacity = 3;
    private readonly List<IHoldable> carried = new List<IHoldable>(BasketCapacity);

    public IHoldable Held
    {
        get
        {
            for (int i = carried.Count - 1; i >= 0; i--)
                if (Owns(carried[i])) return carried[i];
            return null;
        }
    }

    public bool IsHolding => Held != null;
    public int CarryCount
    {
        get
        {
            int count = 0;
            foreach (var item in carried)
                if (Owns(item)) count++;
            return count;
        }
    }

    /// <summary>The top item goes first in the HUD and at every station.</summary>
    public ClothBase BasketItemAt(int index)
    {
        for (int i = carried.Count - 1; i >= 0; i--)
        {
            if (!Owns(carried[i])) continue;
            if (index-- == 0) return carried[i] as ClothBase;
        }
        return null;
    }

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private HandCarry hands;
    // double-deck basket: the team's woven basket in both hands (fills up with the clothes in it)
    private SpriteRenderer basket;
    private int basketShown = -1; // clothes the basket shows (-1: not carried)
    private float basketAnim;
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
    /// <summary>Slow while time stands still (focus time) and with more than one cloth in the double-deck
    /// basket (2 clothes: 80 %, 3 clothes: 60 %).</summary>
    public float SpeedMultiplier => FocusTime.PlayerSpeed * (1f - 0.2f * Mathf.Max(0, CarryCount - 1));
    /// <summary>Tests: press Space with no station in front (shoo a kid / pick something up from the floor).</summary>
    public void DebugInteract() => DoInteract(null, true);
    public void DebugInteractAt(Station st) => DoInteract(st, true);

    /// <summary>Tests: give the player a push (as if they were walking that way).</summary>
    public void DebugPush(Vector2 v) { if (rb != null) rb.velocity = v; }
    public float DebugSpeed => rb != null ? rb.velocity.magnitude : 0f;

    /// <summary>Sliding on foam right now.</summary>
    public bool Slipping { get; private set; }
    private float slideFx, wetShoes;

    /// <summary>Slid on foam into something: dizzy for a moment (can't move or work, stars circle the head).
    /// A slide that hits nothing stays a plain slide.</summary>
    public bool Stunned => stunLeft > 0f;
    private float stunLeft, stunImmune;
    private Transform stars;
    private SpriteRenderer[] starSprites;

    private void OnCollisionEnter2D(Collision2D c)
    {
        if (!Slipping || Stunned || stunImmune > 0f || c.collider.isTrigger) return;
        if (c.relativeVelocity.magnitude < GameData.Balance.foamStunSpeed) return;
        var contact = c.GetContact(0);
        Stun(GameData.Balance.foamStunTime, contact.point, contact.normal);
    }

    /// <summary>Knock the player dizzy (also for tests).</summary>
    public void Stun(float seconds, Vector2 at, Vector2 away)
    {
        EndWork();
        stunLeft = seconds;
        rb.velocity = away.normalized * 2.2f; // a small bounce off what they hit
        Fx.Burst(at, new Color(1f, 0.9f, 0.4f), 8, 2.2f);
        Fx.Burst(at, new Color(0.9f, 0.97f, 1f), 6, 1.6f);
        AudioManager.Play(AudioManager.Sfx.PutDown, 1f, 0.4f, 0.05f); // a thud
        if (stars == null)
        {
            stars = new GameObject("DizzyStars").transform;
            stars.SetParent(transform, false);
            starSprites = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                var s = new GameObject("Star" + i).AddComponent<SpriteRenderer>();
                s.transform.SetParent(stars, false);
                s.sprite = PixelArt.Get("star");
                s.sortingOrder = 60;
                starSprites[i] = s;
            }
        }
        stars.gameObject.SetActive(true);
        UpdateStars();
    }

    private void UpdateStars()
    {
        if (stars == null) return;
        // three stars on a flat ellipse round the head; the ones at the back are smaller and dimmer
        for (int i = 0; i < starSprites.Length; i++)
        {
            float a = Time.time * 7f + i * Mathf.PI * 2f / starSprites.Length;
            float depth = Mathf.Sin(a);                                  // -1 front .. 1 back
            starSprites[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 0.36f, 0.95f + depth * 0.09f, 0f);
            float k = 1.35f - depth * 0.35f;
            starSprites[i].transform.localScale = new Vector3(k, k, 1f);
            starSprites[i].transform.localRotation = Quaternion.identity; // upright (a turned pixel star breaks up)
            starSprites[i].color = new Color(1f, 1f, 1f, 0.75f - depth * 0.25f);
            starSprites[i].sortingOrder = depth > 0f ? 8 : 60;               // behind the head at the back
        }
        stars.localPosition = new Vector3(Mathf.Sin(Time.time * 3f) * 0.04f, 0f, 0f);
    }

    private void EndStun()
    {
        stunLeft = 0f;
        stunImmune = 0.8f; // don't get knocked out again straight away by the same wall
        if (stars != null) stars.gameObject.SetActive(false);
    }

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
            // P2: the arrow keys (right hand), Right Ctrl picks up / puts down, Right Shift works
            x = (Any(KeyCode.RightArrow) ? 1f : 0f) - (Any(KeyCode.LeftArrow) ? 1f : 0f);
            y = (Any(KeyCode.UpArrow) ? 1f : 0f) - (Any(KeyCode.DownArrow) ? 1f : 0f);
        }
        return new Vector2(x, y);
    }

    private bool InteractDown => Index == 0 ? Input.GetKeyDown(KeyCode.Space) : AnyDown(KeyCode.RightControl);
    private bool WorkDown => Index == 0 ? Input.GetKeyDown(KeyCode.E) : AnyDown(KeyCode.RightShift);
    private bool WorkHeld => Index == 0 ? Input.GetKey(KeyCode.E) : Any(KeyCode.RightShift);
    /// <summary>The mouse belongs to P1.</summary>
    private bool UsesMouse => Index == 0;

    /// <summary>What this player's keys are, for hints ("Space" / "U").</summary>
    public string InteractKey => Index == 0 ? "Space" : "R-Ctrl";
    public string WorkKey => Index == 0 ? "E" : "R-Shift";
    public string BasketKey => Index == 0 ? "Q" : "/";

    private bool CanAct => GameManager.Instance != null && GameManager.Instance.IsRunning && Time.timeScale > 0f;

    private void Update()
    {
        if (!CanAct)
        {
            moveInput = Vector2.zero;
            EndWork();
            return;
        }

        if (stunImmune > 0f) stunImmune -= Time.deltaTime;
        if (Stunned)
        {
            // dizzy: no walking, no work, no picking up - just the stars going round
            stunLeft -= Time.deltaTime;
            moveInput = Vector2.zero;
            EndWork();
            UpdateStars();
            if (anim != null) anim.Set(facing, false);
            if (stunLeft <= 0f) EndStun();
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
        if (RandomEventManager.BasketActive && Input.GetKeyDown(Index == 0 ? KeyCode.Q : KeyCode.Slash))
        {
            TryBasketPickup(target);
        }
        else if (InteractDown)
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
        if (Stunned) { rb.velocity *= Mathf.Max(0f, 1f - 7f * Time.fixedDeltaTime); return; } // the bounce dies out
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

    private bool Owns(IHoldable item) => (item as Object) != null && item.transform.parent == transform;

    public void Hold(IHoldable item)
    {
        if ((item as Object) == null || IsHolding) return;
        AddCarried(item);
    }

    /// <summary>Room for one more cloth: empty hands, or during the double-deck basket a basket of clothes that is not full
    /// (catching an overclocked machine's cloth, feeding a static-stuck one).</summary>
    public bool CanTakeCloth => !IsHolding || (RandomEventManager.BasketActive && Held is ClothBase && CarryCount < BasketCapacity);

    /// <summary>Take a cloth into the hands or, during the basket, onto the basket. False when there is no room.</summary>
    public bool TakeCloth(ClothBase cloth)
    {
        if (cloth == null || !CanTakeCloth) return false;
        AddCarried(cloth);
        return true;
    }

    internal void HoldSwap(IHoldable item)
    {
        if ((item as Object) != null) AddCarried(item);
    }

    internal bool TryBasketPickup(Station station)
    {
        if (!RandomEventManager.BasketActive || station == null) return false;
        if (CarryCount >= BasketCapacity || (IsHolding && !(Held is ClothBase)))
        {
            HUD.Toast(IsHolding && !(Held is ClothBase) ? "Put the tool down before using the basket." : "Basket full.", HUD.Warn);
            return false;
        }

        var cloth = station.TakeForBasket(this);
        if (cloth == null)
        {
            HUD.Toast("No loose laundry to collect here.", HUD.Info);
            return false;
        }
        AddCarried(cloth);
        return true;
    }

    private void AddCarried(IHoldable item)
    {
        var oldTop = Held as ClothBase;
        if (oldTop != null) oldTop.SetHidden(true);
        item.CurrentStation = null;
        item.AttachTo(transform, 12);
        carried.Add(item);
        ShowHeld(item);
        AudioManager.Play(item is UpgradeKit ? AudioManager.Sfx.Kit : AudioManager.Sfx.Pickup, 0.8f, 1.2f, 0.08f);
    }

    /// <summary>Clothes in the basket while it is carried (the double-deck basket event, or still more than one
    /// cloth after it), -1 when no basket is carried. Only with the team's basket art.</summary>
    private int BasketLoad
    {
        get
        {
            bool clothesOnly = Held == null || Held is ClothBase;
            if (!clothesOnly || !(RandomEventManager.BasketActive || CarryCount > 1)) return -1;
            return ThirdPartyArt.Basket(0) != null ? CarryCount : -1;
        }
    }

    private void ShowHeld(IHoldable item)
    {
        int load = BasketLoad;
        basketShown = load;
        if (load >= 0)
        {
            // the basket in both hands, the clothes in it (its picture shows how full it is)
            foreach (var c in carried) if (c is ClothBase bc && Owns(c)) bc.SetHidden(true);
            if (basket == null)
            {
                basket = new GameObject("Basket").AddComponent<SpriteRenderer>();
                basket.transform.SetParent(transform, false);
            }
            basket.gameObject.SetActive(true);
            basket.sprite = ThirdPartyArt.Basket(load)[0];
            hands.Carry(basket.transform, order => basket.sortingOrder = order, 1f);
            hands.Tick(facing, moveInput.sqrMagnitude > 0.01f);
            return;
        }
        if (basket != null && basket.gameObject.activeSelf)
        {
            if (hands.Item == basket.transform) hands.Drop();
            basket.gameObject.SetActive(false);
        }
        if (item == null)
        {
            hands.Drop();
            return;
        }
        if (item is ClothBase cloth)
        {
            cloth.SetHidden(false);
            hands.Carry(item.transform, cloth.SetSorting, ClothBase.Size);
        }
        else
        {
            var renderer = item.gameObject.GetComponent<SpriteRenderer>();
            hands.Carry(item.transform, order => { if (renderer != null) renderer.sortingOrder = order; }, 0.5f);
        }
        hands.Tick(facing, moveInput.sqrMagnitude > 0.01f);
    }

    public IHoldable Release()
    {
        var item = Held;
        if (item == null) return null;
        carried.Remove(item);
        item.transform.SetParent(null, true);
        if (item is ClothBase released)
        {
            released.transform.localScale = Vector3.one * ClothBase.Size;
            released.SetHidden(false); // it was in the basket
        }
        ShowHeld(Held);
        AudioManager.Play(AudioManager.Sfx.PutDown, 0.8f, 1.2f, 0.08f);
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
        if (carried.RemoveAll(item => !Owns(item)) > 0 || BasketLoad != basketShown) ShowHeld(Held);
        bool moving = moveInput.sqrMagnitude > 0.01f;
        if (basketShown >= 0 && basket != null)
        {
            // the clothes in the basket bounce a little while walking (the sheet's 4 frames, 175 ms each)
            basketAnim = moving ? basketAnim + Time.deltaTime : 0f;
            var frames = ThirdPartyArt.Basket(basketShown);
            if (frames != null) basket.sprite = frames[(int)(basketAnim / 0.175f) % frames.Length];
        }
        hands.Tick(facing, moving);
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
        // static cling: with free hands (or room on the basket), the first cloth stuck to you goes in
        if (st != null && CanTakeCloth && StaticCling.FeedFirst(this))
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
