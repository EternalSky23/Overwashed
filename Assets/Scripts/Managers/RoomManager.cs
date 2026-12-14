using UnityEngine;

public enum Room
{
    Front, // 外場: entrance, customers, counter
    Back,  // 內場: workshop with all machines
}

/// <summary>
/// Two spaces (TA feedback): the FRONT DESK where customers drop off / pick up clothes, and the WORKSHOP
/// with the machines. Walking through the door between them switches the camera to the other room at once (a cut,
/// no fade: the player is in and out of that door all the time).
/// The front desk lies right below the workshop in world space, so the door is a real opening in the wall between
/// them: you walk through it and the camera slides up or down to the other room.
/// </summary>
public class RoomManager : MonoBehaviour
{
    public static RoomManager Instance { get; private set; }

    public static readonly Rect BackBounds = new Rect(-10.1f, -5.6f, 20.2f, 10.15f);
    /// <summary>The front desk is the workshop's size, straight below it (its back wall touches the workshop's bottom wall).</summary>
    public const float FrontDY = -10.15f;
    public static readonly Rect FrontBounds = new Rect(-10.1f, -5.6f + FrontDY, 20.2f, 10.15f);
    /// <summary>A spot of the front desk in its own frame (x across the room, y as in the workshop) -> world.</summary>
    public static Vector2 Front(float x, float y) => new Vector2(x, y + FrontDY);
    /// <summary>Width of the opening between the two rooms.</summary>
    public const float RoomDoorGap = 1.4f;

    /// <summary>Door trigger centres and the spot you appear at when you arrive in that room.
    /// The front desk door is in the middle of its back (top) wall, the workshop door in the middle of its bottom wall,
    /// so walking "up" from the front desk leads into the workshop and walking "down" leads back.</summary>
    public static readonly Vector2 FrontDoor = Front(0f, 3.0f);
    public static readonly Vector2 FrontArrive = Front(0f, 1.9f);
    public static readonly Vector2 BackDoor = new Vector2(0f, -5.25f);
    public static readonly Vector2 BackArrive = new Vector2(0f, -4.2f);
    /// <summary>Street entrance of the front room (customers and kids come in here).</summary>
    public static readonly Vector2 Entrance = Front(0f, -5.3f);
    /// <summary>Out on the street, straight below the entrance: where customers and kids appear and disappear.</summary>
    public static Vector2 Street => new Vector2(Entrance.x, FrontBounds.yMin - 1.0f);
    /// <summary>Just inside the entrance, straight above it.</summary>
    public static Vector2 DoorInside => new Vector2(Entrance.x, FrontBounds.yMin + 0.9f);

    /// <summary>
    /// Where to head for on the way from pos to target so that the street entrance is really walked through
    /// (not cut diagonally across the wall): leaving, first to just inside the door, then straight down out of it;
    /// coming in, straight up through it first. lane = on that straight bit (walk it exactly, nobody sidesteps).
    /// </summary>
    public static Vector2 ViaEntrance(Vector2 pos, Vector2 target, out bool lane)
    {
        lane = false;
        if (RoomOf(pos) != Room.Front) return target;
        float x = Entrance.x, yIn = DoorInside.y;
        if (target.y < FrontBounds.yMin) // heading out to the street
        {
            if (Mathf.Abs(pos.x - x) < 0.15f && pos.y < yIn + 0.15f) { lane = true; return new Vector2(x, target.y); }
            return DoorInside;
        }
        if (pos.y < yIn - 0.05f && Mathf.Abs(pos.x - x) < 0.8f) { lane = true; return DoorInside; } // coming in
        return target;
    }

    public Room Current { get; private set; } = Room.Front;
    public bool InTransit { get; private set; }
    /// <summary>Two players: the camera always shows both rooms (front desk below the workshop).</summary>
    public bool BothRooms { get; private set; }

    private CameraFit cameraFit;

    public static Room RoomOf(Vector2 p) => p.y < BackBounds.yMin ? Room.Front : Room.Back;

    /// <summary>
    /// Inside the doorway between the rooms (from the front desk's door spot up to the workshop's): someone walking
    /// there goes straight through, to the arrive spot of target's room.
    /// </summary>
    public static bool InDoorway(Vector2 p) =>
        Mathf.Abs(p.x - FrontDoor.x) < 0.2f && p.y > FrontDoor.y - 0.1f && p.y < BackDoor.y + 0.1f;

    /// <summary>
    /// In or right around the narrow doorway between the rooms: nobody sidesteps or bumps into anyone here (two
    /// people meeting head-on in it would otherwise block each other for good); they just pass.
    /// </summary>
    public static bool NearDoorway(Vector2 p) =>
        Mathf.Abs(p.x - FrontDoor.x) < 1.3f && p.y > FrontDoor.y - 0.8f && p.y < BackDoor.y + 1.3f;

    /// <summary>
    /// For someone walking (not the player) from pos to target: the spot to head for now. In the other room: its door,
    /// then straight through the doorway. lane = in the doorway (walk it exactly, no path finding, nobody sidesteps).
    /// </summary>
    public static Vector2 ViaRoomDoor(Vector2 pos, Vector2 target, out bool lane)
    {
        var to = RoomOf(target);
        lane = InDoorway(pos);
        if (lane) return ArriveOf(to);
        var here = RoomOf(pos);
        if (to == here) return target;
        if (Vector2.Distance(pos, DoorOf(here)) < 0.1f) { lane = true; return ArriveOf(to); }
        return DoorOf(here);
    }
    public static Room Other(Room r) => r == Room.Front ? Room.Back : Room.Front;
    public static Vector2 DoorOf(Room r) => r == Room.Front ? FrontDoor : BackDoor;
    public static Vector2 ArriveOf(Room r) => r == Room.Front ? FrontArrive : BackArrive;
    public static Rect BoundsOf(Room r) => r == Room.Front ? FrontBounds : BackBounds;
    public static string NameOf(Room r) => r == Room.Front ? "FRONT DESK" : "WORKSHOP";

    public void Init(CameraFit fit)
    {
        Instance = this;
        cameraFit = fit;
        // a curtain in the background colour over the room you are not in (it would show behind the HUD bars);
        // lifted while the camera slides
        Color bg = Camera.main != null ? Camera.main.backgroundColor : Color.black;
        frontCurtain = Curtain("FrontCurtain", new Rect(-40f, FrontBounds.yMin - 30f, 80f, BackBounds.yMin - (FrontBounds.yMin - 30f)), bg);
        backCurtain = Curtain("BackCurtain", new Rect(-40f, BackBounds.yMin, 80f, 40f), bg);
        ShowRoom(Current);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Point the camera at a room at once (no slide).</summary>
    public void ShowRoom(Room room)
    {
        Current = room;
        InTransit = false;
        SetCamera(BoundsOf(room));
        UpdateCurtains(true);
    }

    private SpriteRenderer frontCurtain, backCurtain;

    private static SpriteRenderer Curtain(string name, Rect r, Color c)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("white");
        sr.color = c;
        sr.sortingOrder = 500; // over everything in the world (labels, bars, floating text); the HUD is drawn over it
        sr.transform.position = r.center;
        sr.transform.localScale = new Vector3(r.width / sr.sprite.bounds.size.x, r.height / sr.sprite.bounds.size.y, 1f);
        return sr;
    }

    private void UpdateCurtains(bool instant)
    {
        foreach (var (sr, room) in new[] { (frontCurtain, Room.Front), (backCurtain, Room.Back) })
        {
            if (sr == null) continue;
            float want = !InTransit && !BothRooms && Current != room ? 1f : 0f;
            var c = sr.color;
            c.a = instant || want < c.a ? want : Mathf.MoveTowards(c.a, want, Time.unscaledDeltaTime / 0.2f);
            sr.color = c;
        }
    }

    private void SetCamera(Rect r)
    {
        if (cameraFit == null) return;
        cameraFit.worldBounds = r;
        cameraFit.Fit();
    }

    /// <summary>Put the player in the other room (debug / tests); the camera follows them.</summary>
    public void Transit(PlayerController player)
    {
        player.Teleport(ArriveOf(Other(RoomOf(player.transform.position))));
    }

    /// <summary>Roughly how long the camera takes from room to room at walking speed (for the screenshots).</summary>
    public const float SlideTime = 0.45f;

    /// <summary>
    /// The stretch of the doorway over which the camera moves from one room to the other: from the foot of the
    /// front desk's back wall to just inside the workshop. The camera is tied to where the player is on it (no
    /// timed slide that starts late and has to catch up), so walking through feels like one continuous move;
    /// turning back in the doorway takes the camera back with you.
    /// </summary>
    private static readonly float DoorwayFrom = FrontBounds.yMax - 1.35f, DoorwayTo = BackBounds.yMin + 0.95f;

    /// <summary>0 = camera on the front desk .. 1 = on the workshop, for someone standing at p.</summary>
    public static float CameraBlend(Vector2 p)
    {
        if (Mathf.Abs(p.x - FrontDoor.x) > 1.2f) return RoomOf(p) == Room.Back ? 1f : 0f;
        float t = Mathf.Clamp01((p.y - DoorwayFrom) / (DoorwayTo - DoorwayFrom));
        return t * t * (3f - 2f * t); // gentle at both ends of the doorway
    }

    private void LateUpdate()
    {
        var player = PlayerController.Instance;
        if (player != null)
        {
            Vector2 pos = player.transform.position;
            var room = RoomOf(pos);
            if (room != Current)
            {
                Current = room;
                if (PlayerController.All.Count < 2) AudioManager.Play(AudioManager.Sfx.PutDown, 0.5f, 0.5f);
            }
            // one player: the camera follows them from room to room; two players: always both rooms (front desk
            // below the workshop) on one screen
            float kMin, kMax;
            if (PlayerController.TwoPlayers) { kMin = 0f; kMax = 1f; }
            else kMin = kMax = CameraBlend(pos);
            BothRooms = kMax - kMin > 0.999f;
            InTransit = !BothRooms && ((kMin > 0.001f && kMin < 0.999f) || (kMax > 0.001f && kMax < 0.999f) || kMax - kMin > 0.001f);
            Rect f = FrontBounds, bk = BackBounds;
            Vector2 lo = Vector2.Lerp(f.position, bk.position, kMin), hi = Vector2.Lerp(f.position, bk.position, kMax);
            SetCamera(new Rect(lo, new Vector2(bk.width, hi.y - lo.y + bk.height)));
        }
        UpdateCurtains(false);
    }
}
