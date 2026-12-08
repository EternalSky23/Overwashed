using UnityEngine;

/// <summary>
/// Plays a station's frames (ThirdPartyArt.TryGetAnim) while the station is working, otherwise shows frame 0.
/// </summary>
public class StationAnimator : MonoBehaviour
{
    private const float Fps = 8f;
    private Station station;
    private SpriteRenderer body;
    private Sprite[] frames;
    private float time;

    public static void Attach(Station station, SpriteRenderer body, string key)
    {
        var frames = ThirdPartyArt.TryGetAnim(key);
        if (frames == null) return;
        var a = station.gameObject.AddComponent<StationAnimator>();
        a.station = station;
        a.body = body;
        a.frames = frames;
    }

    private void Update()
    {
        if (station.AnimFrame >= 0) { body.sprite = frames[station.AnimFrame % frames.Length]; return; }
        if (station.Animating) time += Time.deltaTime;
        else time = 0f;
        body.sprite = frames[(int)(time * Fps) % frames.Length];
    }
}
