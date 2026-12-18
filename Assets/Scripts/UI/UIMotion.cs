using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small UI animations for the menu and the tutorial (they run on unscaled time: the tutorial pauses the game).
/// UIBob: floats up and down. UIPulse: breathes in and out. UIPopIn: pops in with a little overshoot each time it is
/// shown, after a delay (cards appearing one after another).
/// </summary>
public class UIBob : MonoBehaviour
{
    public float Amplitude = 6f, Speed = 2f, Phase;
    public float Tilt;                  // degrees it rocks left and right with the bob
    private RectTransform rt;
    private Vector2 home;

    public static UIBob On(Component c, float amplitude, float speed, float phase = 0f, float tilt = 0f)
    {
        var b = c.gameObject.AddComponent<UIBob>();
        b.Amplitude = amplitude; b.Speed = speed; b.Phase = phase; b.Tilt = tilt;
        return b;
    }

    private void Awake() { rt = (RectTransform)transform; home = rt.anchoredPosition; }

    private void Update()
    {
        float s = Mathf.Sin(Time.unscaledTime * Speed + Phase);
        rt.anchoredPosition = home + new Vector2(0f, s * Amplitude);
        if (Tilt != 0f) rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(Time.unscaledTime * Speed + Phase) * Tilt);
    }
}

public class UIPulse : MonoBehaviour
{
    public float Amount = 0.04f, Speed = 3f, Phase;

    public static UIPulse On(Component c, float amount, float speed, float phase = 0f)
    {
        var p = c.gameObject.AddComponent<UIPulse>();
        p.Amount = amount; p.Speed = speed; p.Phase = phase;
        return p;
    }

    private void Update()
    {
        float k = 1f + Mathf.Sin(Time.unscaledTime * Speed + Phase) * Amount;
        transform.localScale = new Vector3(k, k, 1f);
    }
}

public class UIPopIn : MonoBehaviour
{
    public float Delay, Duration = 0.35f;
    private float started;

    public static UIPopIn On(Component c, float delay)
    {
        var p = c.gameObject.AddComponent<UIPopIn>();
        p.Delay = delay;
        return p;
    }

    private void OnEnable()
    {
        started = Time.unscaledTime;
        transform.localScale = Vector3.zero;
    }

    private void Update()
    {
        float t = (Time.unscaledTime - started - Delay) / Duration;
        if (t >= 1f) { transform.localScale = Vector3.one; return; }
        float k = t <= 0f ? 0f : Back(t);
        transform.localScale = new Vector3(k, k, 1f);
    }

    /// <summary>Ease out with an overshoot (goes a bit past 1, then settles).</summary>
    public static float Back(float t)
    {
        const float c = 1.9f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + (c + 1f) * t * t * t + c * t * t;
    }
}

/// <summary>Shared bits to build small animated scenes in the UI (the tutorial's event and cloth demos).</summary>
public static class UIDemo
{
    public static Image Pic(RectTransform parent, string key, Vector2 pos, float size, string name = null)
    {
        var mid = new Vector2(0.5f, 0.5f);
        var img = UIFactory.Panel(parent, name ?? key, Color.white, mid, mid, mid, pos, new Vector2(size, size));
        img.sprite = PixelArt.Icon(key);
        img.preserveAspect = true;
        return img;
    }

    public static Image Box(RectTransform parent, Color color, Vector2 pos, Vector2 size, string name = "Box")
    {
        var mid = new Vector2(0.5f, 0.5f);
        return UIFactory.Panel(parent, name, color, mid, mid, mid, pos, size);
    }

    public static Text Words(RectTransform parent, string text, Vector2 pos, int size, Color color, float width = 200f)
    {
        var mid = new Vector2(0.5f, 0.5f);
        var t = UIFactory.Label(parent, "Text", text, size, color, TextAnchor.MiddleCenter, mid, mid, mid, pos, new Vector2(width, size * 1.6f));
        return t;
    }

    /// <summary>0 before a, 1 after b, a straight line between.</summary>
    public static float Phase(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

    public static float Smooth(float x) => x * x * (3f - 2f * x);

    /// <summary>A hop: 0 at both ends, 1 in the middle.</summary>
    public static float Hop(float x) => Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI);

    public static void At(Graphic g, Vector2 pos) => g.rectTransform.anchoredPosition = pos;

    public static void Scale(Graphic g, float k) => g.rectTransform.localScale = new Vector3(k, k, 1f);

    public static void Alpha(Graphic g, float a)
    {
        var c = g.color; c.a = a; g.color = c;
    }

    private static Sprite arrow;

    /// <summary>A small pixel arrow pointing right, white (tint it with the Image colour).</summary>
    public static Sprite ArrowSprite()
    {
        if (arrow != null) return arrow;
        string[] rows = { "...#.", "....#", "#####", "....#", "...#." }; // top to bottom
        var t = new Texture2D(5, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 5; y++)
            for (int x = 0; x < 5; x++)
                t.SetPixel(x, 4 - y, rows[y][x] == '#' ? Color.white : Color.clear);
        t.Apply();
        return arrow = UnityEngine.Sprite.Create(t, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), 100f);
    }
}

/// <summary>Plays sprite frames on an Image (the menu's washer spinning), with a little rumble.</summary>
public class UIFrames : MonoBehaviour
{
    public Sprite[] Frames;
    public float Fps = 8f, Rumble = 2f;
    private Image img;
    private RectTransform rt;
    private Vector2 home;

    public static UIFrames On(Image img, Sprite[] frames, float fps, float rumble)
    {
        var f = img.gameObject.AddComponent<UIFrames>();
        f.Frames = frames; f.Fps = fps; f.Rumble = rumble;
        return f;
    }

    private void Awake() { img = GetComponent<Image>(); rt = (RectTransform)transform; home = rt.anchoredPosition; }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (Frames != null && Frames.Length > 0) img.sprite = Frames[Mathf.FloorToInt(t * Fps) % Frames.Length];
        rt.anchoredPosition = home + new Vector2(Mathf.Sin(t * 47f) * Rumble, Mathf.Abs(Mathf.Sin(t * 31f)) * Rumble);
    }
}

/// <summary>A title whose letters ride a wave and shimmer (the main menu's OVERWASHED).</summary>
public class UIWaveTitle : MonoBehaviour
{
    private RectTransform[] letters;
    private Text[] texts;
    private Vector2[] home;
    private Color baseColor;

    public static UIWaveTitle Create(RectTransform parent, string text, int size, Color color, Vector2 pos)
    {
        var mid = new Vector2(0.5f, 0.5f);
        var root = UIFactory.Rect(parent, "Wave title", mid, mid, mid, pos, new Vector2(1200f, size * 1.3f));
        var w = root.gameObject.AddComponent<UIWaveTitle>();
        w.baseColor = color;
        // measure each letter with the label font, then lay them out side by side, centred
        var probe = UIFactory.Label(root, "Probe", "", size, color, TextAnchor.MiddleCenter, mid, mid, mid, Vector2.zero, Vector2.one);
        var font = probe.font;
        font.RequestCharactersInTexture(text, size, FontStyle.Bold);
        float[] adv = new float[text.Length];
        float total = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            adv[i] = font.GetCharacterInfo(text[i], out var ci, size, FontStyle.Bold) ? ci.advance : size * 0.6f;
            total += adv[i];
        }
        Destroy(probe.gameObject);
        w.letters = new RectTransform[text.Length];
        w.texts = new Text[text.Length];
        w.home = new Vector2[text.Length];
        float x = -total * 0.5f;
        for (int i = 0; i < text.Length; i++)
        {
            var l = UIFactory.Label(root, text[i].ToString(), text[i].ToString(), size, color, TextAnchor.MiddleCenter, mid, mid, mid,
                new Vector2(x + adv[i] * 0.5f, 0f), new Vector2(adv[i] + size, size * 1.3f));
            l.fontStyle = FontStyle.Bold;
            w.letters[i] = l.rectTransform;
            w.texts[i] = l;
            w.home[i] = l.rectTransform.anchoredPosition;
            x += adv[i];
        }
        return w;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < letters.Length; i++)
        {
            float s = Mathf.Sin(t * 3.2f - i * 0.55f);
            letters[i].anchoredPosition = home[i] + new Vector2(0f, s * 9f);
            letters[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(t * 3.2f - i * 0.55f) * 4f);
            // a soapy shimmer running along the letters
            float glint = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(t * 0.6f, 2.2f) * letters.Length - i) / 1.5f);
            texts[i].color = Color.Lerp(baseColor, new Color(0.55f, 0.95f, 1f), glint * 0.8f);
        }
    }
}
