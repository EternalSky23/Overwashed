using UnityEngine;

/// <summary>
/// The street entrance's automatic glass door: slides open when someone comes near (inside or out on the street)
/// and closes again behind them. Purely visual: the opening in the wall is always passable.
/// </summary>
public class EntranceDoor : MonoBehaviour
{
    /// <summary>Area (around the door) where someone opens it.</summary>
    private Rect sense;
    private SpriteRenderer sr;
    private float open;
    private readonly Sprite[] frames = new Sprite[PixelArt.EntranceDoorFrames];

    public bool IsOpen => open > 0.99f;

    /// <summary>bottom: the floor's bottom edge, where the track lies.</summary>
    public static EntranceDoor Create(float x, float bottom)
    {
        var go = new GameObject("EntranceDoor");
        go.transform.position = new Vector2(x, bottom + 11f / 16f);
        var d = go.AddComponent<EntranceDoor>();
        d.sr = go.AddComponent<SpriteRenderer>();
        for (int i = 0; i < d.frames.Length; i++) d.frames[i] = PixelArt.Get("entrance_door_" + i);
        d.sr.sprite = d.frames[0];
        d.sr.sortingOrder = 2;
        d.sense = new Rect(x - 1.5f, bottom - 1.6f, 3f, 4.2f);
        // the leaves stand on the track: someone inside the shop just above it is behind the glass
        Crowd.RegisterProp(d.sr, null, 0.1f, true);
        return d;
    }

    private void Update()
    {
        bool someone = Crowd.AnyCharacterIn(sense);
        open = Mathf.MoveTowards(open, someone ? 1f : 0f, Time.deltaTime * (someone ? 4f : 2.5f));
        sr.sprite = frames[Mathf.RoundToInt(open * (frames.Length - 1))];
    }
}
