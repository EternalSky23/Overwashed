using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum Room
{
    Front, // 外場: entrance, customers, counter
    Back,  // 內場: workshop with all machines
}

/// <summary>
/// Two spaces (TA feedback): the FRONT DESK where customers drop off / pick up clothes, and the WORKSHOP
/// with the machines. Walking through the door between them fades the screen and moves the camera.
/// Both rooms exist side by side in world space; the camera only shows the current one.
/// </summary>
public class RoomManager : MonoBehaviour
{
    public static RoomManager Instance { get; private set; }

    public static readonly Rect BackBounds = new Rect(-10.1f, -5.6f, 20.2f, 10.15f);
    public static readonly Rect FrontBounds = new Rect(-50.1f, -5.6f, 20.2f, 10.15f);

    /// <summary>Door trigger centres and the spot you appear at when you arrive in that room.
    /// The front desk door is in the middle of its back (top) wall, the workshop door in the middle of its bottom wall,
    /// so walking "up" from the front desk leads into the workshop and walking "down" leads back.</summary>
    public static readonly Vector2 FrontDoor = new Vector2(-40f, 3.0f);
    public static readonly Vector2 FrontArrive = new Vector2(-40f, 1.9f);
    public static readonly Vector2 BackDoor = new Vector2(0f, -5.25f);
    public static readonly Vector2 BackArrive = new Vector2(0f, -4.2f);
    /// <summary>Street entrance of the front room (customers and kids come in here).</summary>
    public static readonly Vector2 Entrance = new Vector2(-40f, -5.3f);

    public Room Current { get; private set; } = Room.Front;
    public bool InTransit { get; private set; }

    private Image fade;
    private CameraFit cameraFit;

    public static Room RoomOf(Vector2 p) => p.x < -20f ? Room.Front : Room.Back;
    public static Room Other(Room r) => r == Room.Front ? Room.Back : Room.Front;
    public static Vector2 DoorOf(Room r) => r == Room.Front ? FrontDoor : BackDoor;
    public static Vector2 ArriveOf(Room r) => r == Room.Front ? FrontArrive : BackArrive;
    public static Rect BoundsOf(Room r) => r == Room.Front ? FrontBounds : BackBounds;
    public static string NameOf(Room r) => r == Room.Front ? "FRONT DESK" : "WORKSHOP";

    public void Init(CameraFit fit)
    {
        Instance = this;
        cameraFit = fit;
        var canvas = UIFactory.CreateCanvas("Fade Canvas", 90);
        fade = UIFactory.Stretch(canvas.transform, "Fade", new Color(0.05f, 0.04f, 0.08f, 0f), false);
        ShowRoom(Current);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Point the camera at a room (no fade).</summary>
    public void ShowRoom(Room room)
    {
        Current = room;
        if (cameraFit != null)
        {
            cameraFit.worldBounds = BoundsOf(room);
            cameraFit.Fit();
        }
    }

    /// <summary>Walk the player through the door into the other room.</summary>
    public void Transit(PlayerController player)
    {
        if (InTransit) return;
        StartCoroutine(TransitRoutine(player));
    }

    private IEnumerator TransitRoutine(PlayerController player)
    {
        InTransit = true;
        var to = Other(RoomOf(player.transform.position));
        AudioManager.Play(AudioManager.Sfx.PutDown, 0.5f, 0.5f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.15f)
        {
            fade.color = new Color(0.05f, 0.04f, 0.08f, t);
            yield return null;
        }
        fade.color = new Color(0.05f, 0.04f, 0.08f, 1f);
        player.Teleport(ArriveOf(to));
        ShowRoom(to);
        yield return new WaitForSecondsRealtime(0.1f);
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.2f)
        {
            fade.color = new Color(0.05f, 0.04f, 0.08f, t);
            yield return null;
        }
        fade.color = new Color(0.05f, 0.04f, 0.08f, 0f);
        InTransit = false;
    }
}

/// <summary>Trigger at a door: the player walking into it changes room.</summary>
public class DoorPortal : MonoBehaviour
{
    /// <param name="visual">sprite drawn for the door ("door" = door in a wall, "doorway" = opening in the bottom wall)</param>
    public static DoorPortal Create(Vector2 pos, Vector2 size, string visual, Vector2 visualOffset, string label, Vector2 labelOffset)
    {
        var go = new GameObject("Door");
        go.transform.position = pos;
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = size;
        var door = go.AddComponent<DoorPortal>();

        var sr = new GameObject("Sprite").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(go.transform, false);
        sr.transform.localPosition = visualOffset;
        sr.sprite = PixelArt.Get(visual);
        sr.sortingOrder = -90;
        WorldText.Create(go.transform, labelOffset, label, 0.26f, new Color(1f, 0.95f, 0.6f), 30);
        return door;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponent<PlayerController>();
        if (player != null && RoomManager.Instance != null) RoomManager.Instance.Transit(player);
    }
}
