using System;
using UnityEngine;
using UnityEngine.UI;
using EventKind = RandomEventManager.EventKind;
using static UIDemo;

/// <summary>
/// A looping little scene for one random event, like a GIF (tutorial): built from the game's own sprites in a
/// small stage and moved by time. Runs on unscaled time (the tutorial pauses the game).
/// </summary>
public class EventDemo : MonoBehaviour
{
    private float period = 3.2f;
    private Action<float> tick;
    private float started;
    private RectTransform stage;
    private Vector2 size;

    private static readonly Color Floor = new Color32(52, 70, 92, 255);
    private static readonly Color Back = new Color32(33, 48, 68, 255);

    /// <summary>Make the scene for 'kind' filling 'parent' (a stage of the given size, centred).</summary>
    public static EventDemo Create(RectTransform parent, EventKind kind, Vector2 size)
    {
        var mid = new Vector2(0.5f, 0.5f);
        var bg = UIFactory.Panel(parent, "Stage", Back, mid, mid, mid, Vector2.zero, size);
        bg.gameObject.AddComponent<RectMask2D>();
        UIFactory.Panel(bg.transform, "Floor", Floor, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, size.y * 0.38f));
        var d = bg.gameObject.AddComponent<EventDemo>();
        d.stage = bg.rectTransform;
        d.size = size;
        d.Build(kind);
        return d;
    }

    private void OnEnable() => started = Time.unscaledTime;

    private void Update()
    {
        if (tick == null) return;
        tick(Mathf.Repeat(Time.unscaledTime - started, period));
    }

    // the floor line (where feet stand), in stage coordinates (centre = 0,0)
    private float Ground => -size.y * 0.5f + size.y * 0.30f;

    private Image Put(string key, float x, float y, float s) => Pic(stage, key, new Vector2(x, y), s);

    private static void Face(Graphic g, bool right) // the sprites look left or right: flip x
    {
        var k = g.rectTransform.localScale;
        g.rectTransform.localScale = new Vector3(Mathf.Abs(k.x) * (right ? 1f : -1f), k.y, 1f);
    }

    private static void Walk(Graphic g, Vector2 p, float t) // a little step bounce while walking
    {
        At(g, p + new Vector2(0f, Mathf.Abs(Mathf.Sin(t * 14f)) * 4f));
    }

    private void Build(EventKind kind)
    {
        float g = Ground, w = size.x * 0.5f;
        switch (kind)
        {
            case EventKind.Kit:
            {
                period = 3.4f;
                var washer = Put("washer", w * 0.55f, g + 34, 74);
                var kit = Put("kit", -w * 0.4f, g + 140, 42);
                var x2 = Words(stage, "<b>2x</b>", new Vector2(w * 0.55f, g + 92), 30, new Color(1f, 0.85f, 0.3f));
                var spark = Put("spark", w * 0.55f, g + 60, 26);
                tick = t =>
                {
                    float fall = Phase(t, 0f, 0.5f), slide = Smooth(Phase(t, 0.9f, 1.6f));
                    float y = Mathf.Lerp(g + 140, g + 14, fall * fall) + Hop(Phase(t, 0.5f, 0.8f)) * 14f;
                    At(kit, new Vector2(Mathf.Lerp(-w * 0.4f, w * 0.42f, slide), y + Hop(slide) * 30f));
                    kit.enabled = t < 1.7f;
                    bool boosted = t >= 1.7f;
                    float shake = boosted ? Mathf.Sin(t * 60f) * 3f : 0f;
                    At(washer, new Vector2(w * 0.55f + shake, g + 34));
                    x2.enabled = spark.enabled = boosted;
                    Scale(x2, boosted ? PopScale(t - 1.7f) : 0f);
                    At(spark, new Vector2(w * 0.55f + Mathf.Cos(t * 9f) * 40f, g + 40 + Mathf.Sin(t * 9f) * 30f));
                };
                break;
            }
            case EventKind.Kid:
            {
                period = 3.6f;
                var shirt = Put(PixelArt.ClothKey(ClothType.Shirt, 1), 0, g + 18, 46);
                var stain = Put("stain", 4, g + 16, 22);
                var kid = Put("kid", -w - 30, g + 24, 52);
                var bang = Words(stage, "<b>!</b>", Vector2.zero, 30, new Color(1f, 0.45f, 0.4f), 40);
                var boss = Put("player", w + 30, g + 30, 62);
                tick = t =>
                {
                    float runIn = Smooth(Phase(t, 0f, 1.0f)), flee = Phase(t, 2.3f, 3.1f);
                    float kx = flee > 0f ? Mathf.Lerp(-20f, -w - 40f, flee) : Mathf.Lerp(-w - 30f, -20f, runIn);
                    Walk(kid, new Vector2(kx, g + 24), t);
                    Face(kid, flee <= 0f);
                    stain.enabled = t >= 1.05f;
                    Scale(stain, stain.enabled ? PopScale(t - 1.05f) : 0f);
                    float bx = Mathf.Lerp(w + 30f, 50f, Smooth(Phase(t, 1.5f, 2.3f)));
                    Walk(boss, new Vector2(bx, g + 30), t);
                    Face(boss, false);
                    bang.enabled = t >= 1.9f && t < 3.1f;
                    At(bang, new Vector2(kx, g + 72 + Hop(Phase(t, 1.9f, 2.2f)) * 8f));
                };
                break;
            }
            case EventKind.Focus:
            {
                period = 3.4f;
                var tint = Box(stage, new Color(0.45f, 0.6f, 1f, 0f), Vector2.zero, size, "Tint");
                var clock = Put("deco_clock", -w * 0.55f, g + 80, 56);
                var hand = Box(stage, new Color(0.15f, 0.12f, 0.2f), new Vector2(-w * 0.55f, g + 80), new Vector2(3, 20), "Hand");
                hand.rectTransform.pivot = new Vector2(0.5f, 0f);
                var glass = Put("event_focus", 0, g + 84, 44);
                var boss = Put("player", -w * 0.1f, g + 30, 62);
                tick = t =>
                {
                    bool frozen = t > 0.8f && t < 3.0f;
                    float a = frozen ? 0.3f * Phase(t, 0.8f, 1.1f) : 0f;
                    tint.color = new Color(0.45f, 0.6f, 1f, a);
                    float ang = t < 0.8f ? -t * 900f : -720f;
                    hand.rectTransform.localRotation = Quaternion.Euler(0, 0, ang);
                    glass.rectTransform.localRotation = Quaternion.Euler(0, 0, Smooth(Phase(t, 0.5f, 0.9f)) * 180f);
                    float px = frozen ? Mathf.Lerp(-w * 0.1f, w * 0.6f, Phase(t, 1.0f, 3.0f)) : t >= 3.0f ? w * 0.6f : -w * 0.1f;
                    Walk(boss, new Vector2(px, g + 30), frozen ? t * 0.4f : 0f);
                    Face(boss, true);
                };
                break;
            }
            case EventKind.Overclock:
            {
                period = 3.0f;
                var washer = Put("washer", -w * 0.45f, g + 34, 78);
                var bolt = Put("bolt", -w * 0.45f, g + 96, 30);
                var four = Words(stage, "<b>4x</b>", new Vector2(-w * 0.1f, g + 100), 30, new Color(1f, 0.6f, 0.15f));
                var cloth = Put(PixelArt.ClothKey(ClothType.TShirt, 2), -w * 0.45f, g + 30, 38);
                var boss = Put("player", w * 0.55f, g + 30, 62);
                tick = t =>
                {
                    float shake = Phase(t, 0f, 1.2f) * 6f;
                    At(washer, new Vector2(-w * 0.45f + Mathf.Sin(t * 70f) * shake, g + 34 + Mathf.Cos(t * 55f) * shake * 0.5f));
                    bolt.enabled = Mathf.Repeat(t * 6f, 1f) < 0.6f;
                    Scale(four, PopScale(t - 0.3f));
                    float fly = Phase(t, 1.25f, 1.9f);
                    cloth.enabled = t >= 1.25f;
                    var from = new Vector2(-w * 0.45f, g + 30); var to = new Vector2(w * 0.55f - 4f, g + 44);
                    At(cloth, Vector2.Lerp(from, to, fly) + new Vector2(0f, Hop(fly) * 60f));
                    cloth.rectTransform.localRotation = Quaternion.Euler(0, 0, fly < 1f ? -fly * 360f : 0f);
                    Face(boss, false);
                    At(boss, new Vector2(w * 0.55f, g + 30 + (fly >= 1f ? Hop(Phase(t, 1.9f, 2.2f)) * 8f : 0f)));
                };
                break;
            }
            case EventKind.Nano:
            {
                period = 3.2f;
                var cloth = Put(PixelArt.ClothKey(ClothType.Sweater, 1), 0, g + 22, 56);
                var bottle = Put("event_nano", -30, g + 118, 40);
                var drops = new Image[5];
                for (int i = 0; i < drops.Length; i++) drops[i] = Put("spark", 0, 0, 14);
                var star = Put("star_big", w * 0.45f, g + 70, 44);
                var ring = Words(stage, "<b>✓</b>", new Vector2(w * 0.45f, g + 26), 26, new Color(0.45f, 0.95f, 0.6f), 40);
                tick = t =>
                {
                    bottle.rectTransform.localRotation = Quaternion.Euler(0, 0, -Smooth(Phase(t, 0f, 0.5f)) * 120f + (t > 1.6f ? Smooth(Phase(t, 1.6f, 2f)) * 120f : 0f));
                    for (int i = 0; i < drops.Length; i++)
                    {
                        float d = Phase(t, 0.5f + i * 0.15f, 1.0f + i * 0.15f);
                        drops[i].enabled = d > 0f && d < 1f;
                        At(drops[i], new Vector2(-10 + i * 6, Mathf.Lerp(g + 100, g + 30, d)));
                    }
                    float glow = Phase(t, 1.2f, 1.5f);
                    cloth.color = Color.Lerp(Color.white, new Color(0.75f, 1f, 0.92f), glow * (0.6f + 0.4f * Mathf.Sin(t * 8f)));
                    star.enabled = ring.enabled = t > 1.6f;
                    Scale(star, PopScale(t - 1.6f));
                    Scale(ring, PopScale(t - 1.9f));
                };
                break;
            }
            case EventKind.Vip:
            {
                period = 3.4f;
                Put("counter_h", w * 0.35f, g + 6, 150);
                var vip = Put("vip", -w - 30, g + 30, 60);
                var money = Words(stage, "<b>$ x2</b>", Vector2.zero, 30, new Color(1f, 0.85f, 0.3f), 120);
                tick = t =>
                {
                    float walk = Smooth(Phase(t, 0f, 1.4f));
                    Walk(vip, new Vector2(Mathf.Lerp(-w - 30f, -10f, walk), g + 30), walk < 1f ? t : 0f);
                    Face(vip, true);
                    float up = Phase(t, 1.6f, 2.8f);
                    money.enabled = up > 0f && up < 1f;
                    At(money, new Vector2(-10f, g + 80 + up * 40f));
                    Alpha(money, 1f - up * up);
                    Scale(money, PopScale(t - 1.6f));
                };
                break;
            }
            case EventKind.Foam:
            {
                period = 3.8f;
                Put("washer", -w * 0.62f, g + 34, 70);
                var table = Put("table", w * 0.7f, g + 22, 64);
                var foams = new Image[4];
                for (int i = 0; i < foams.Length; i++) foams[i] = Put(i % 2 == 0 ? "foam_l" : "foam_blob", -w * 0.5f + i * w * 0.4f, g + 2, 60);
                var boss = Put("player", -w * 0.1f, g + 30, 62);
                var stars = new Image[3];
                for (int i = 0; i < stars.Length; i++) stars[i] = Put("star", 0, 0, 18);
                tick = t =>
                {
                    for (int i = 0; i < foams.Length; i++)
                    {
                        float f = Phase(t, i * 0.25f, i * 0.25f + 0.5f);
                        Scale(foams[i], f * (1f + 0.05f * Mathf.Sin(t * 6f + i)));
                    }
                    float slide = Phase(t, 1.2f, 1.75f);
                    float bump = Phase(t, 1.75f, 2.0f);
                    float x = Mathf.Lerp(-w * 0.1f, w * 0.45f, slide * slide) - Hop(bump) * 14f;
                    At(boss, new Vector2(x, g + 30));
                    boss.rectTransform.localRotation = Quaternion.Euler(0, 0, slide > 0f && slide < 1f ? -12f : 0f);
                    Face(boss, true);
                    bool dizzy = t > 1.85f && t < 3.6f;
                    for (int i = 0; i < stars.Length; i++)
                    {
                        stars[i].enabled = dizzy;
                        float a = t * 7f + i * 2.1f;
                        At(stars[i], new Vector2(x + Mathf.Cos(a) * 24f, g + 72 + Mathf.Sin(a) * 6f));
                    }
                };
                break;
            }
            case EventKind.Lavender:
            {
                period = 3.4f;
                var haze = Box(stage, new Color(0.7f, 0.5f, 1f, 0.2f), Vector2.zero, size, "Haze");
                var boss = Put("player", 0, g + 30, 62);
                var q = Words(stage, "<b>?</b>", Vector2.zero, 28, new Color(0.9f, 0.75f, 1f), 40);
                var keyBg = Box(stage, new Color(0.9f, 0.92f, 1f), new Vector2(0, size.y * 0.5f - 30f), new Vector2(46, 38), "Key");
                var key = Words(keyBg.rectTransform, "", Vector2.zero, 26, new Color(0.2f, 0.15f, 0.3f), 46);
                tick = t =>
                {
                    Alpha(haze, 0.16f + 0.1f * Mathf.Sin(t * 4f));
                    bool left = t < 1.6f;
                    key.text = left ? "←" : "→";
                    float press = Mathf.Repeat(t, 1.6f);
                    Scale(keyBg, press > 0.2f && press < 1.3f ? 0.9f : 1f);
                    // pressing left walks right, and the other way round
                    float x = left ? Mathf.Lerp(-w * 0.3f, w * 0.35f, Smooth(Phase(t, 0.2f, 1.3f)))
                                   : Mathf.Lerp(w * 0.35f, -w * 0.3f, Smooth(Phase(t, 1.8f, 2.9f)));
                    bool moving = (t > 0.2f && t < 1.3f) || (t > 1.8f && t < 2.9f);
                    Walk(boss, new Vector2(x, g + 30), moving ? t : 0f);
                    Face(boss, left);
                    At(q, new Vector2(x, g + 76 + Mathf.Sin(t * 6f) * 4f));
                };
                break;
            }
            case EventKind.Power:
            {
                period = 3.8f;
                Put("washer", -w * 0.55f, g + 34, 70);
                var breaker = Put("breaker", w * 0.62f, g + 70, 46);
                var lever = Box(stage, new Color(0.9f, 0.3f, 0.25f), new Vector2(w * 0.62f, g + 70), new Vector2(6, 18), "Lever");
                lever.rectTransform.pivot = new Vector2(0.5f, 0f);
                var dark = Box(stage, new Color(0.02f, 0.02f, 0.05f, 0f), Vector2.zero, size, "Dark");
                var boss = Put("player", -w * 0.1f, g + 30, 62);
                tick = t =>
                {
                    bool off = t > 0.6f && t < 2.5f;
                    Alpha(dark, off ? 0.82f : t >= 2.5f ? 0.82f * (1f - Phase(t, 2.5f, 2.8f)) : 0f);
                    float walk = Smooth(Phase(t, 0.9f, 2.0f));
                    float x = Mathf.Lerp(-w * 0.1f, w * 0.42f, walk);
                    Walk(boss, new Vector2(x, g + 30), walk > 0f && walk < 1f ? t : 0f);
                    Face(boss, true);
                    lever.rectTransform.localRotation = Quaternion.Euler(0, 0, off && t < 2.2f ? 150f : 0f);
                    Scale(breaker, t > 2.2f && t < 2.5f ? 1.12f : 1f);
                };
                break;
            }
            case EventKind.Steam:
            {
                period = 3.6f;
                var clothes = new[]
                {
                    Put(PixelArt.ClothKey(ClothType.TShirt, 0), -w * 0.5f, g + 30, 48),
                    Put(PixelArt.ClothKey(ClothType.Shirt, 0), 0, g + 30, 48),
                    Put(PixelArt.ClothKey(ClothType.Sweater, 0), w * 0.5f, g + 30, 48),
                };
                var puffs = new Image[3];
                var marks = new Text[3];
                for (int i = 0; i < 3; i++)
                {
                    puffs[i] = Put("steam_puff", (i - 1) * w * 0.5f, g + 34, 84);
                    marks[i] = Words(stage, "<b>?</b>", new Vector2((i - 1) * w * 0.5f, g + 34), 34, new Color(0.35f, 0.4f, 0.55f), 40);
                }
                tick = t =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float cover = Phase(t, 0.5f + i * 0.15f, 0.9f + i * 0.15f) * (1f - Phase(t, 2.7f, 3.1f));
                        Scale(puffs[i], cover * (1f + 0.06f * Mathf.Sin(t * 5f + i)));
                        marks[i].enabled = cover > 0.9f;
                        clothes[i].enabled = cover < 0.8f;
                    }
                };
                break;
            }
            case EventKind.Basket:
            {
                period = 3.6f;
                var boss = Put("player", -w * 0.6f, g + 30, 62);
                var basket = Put("event_basket", 0, 0, 40);
                var count = Words(stage, "", new Vector2(0, size.y * 0.5f - 24f), 24, new Color(0.86f, 0.72f, 1f), 100);
                var drop = Put(PixelArt.ClothKey(ClothType.TShirt, 1), 0, 0, 28);
                var baskets = new Sprite[4];
                for (int n = 0; n < 4; n++) { var b = ThirdPartyArt.Basket(n); baskets[n] = b != null && b.Length > 0 ? b[0] : null; }
                tick = t =>
                {
                    int n = Mathf.Min(3, Mathf.FloorToInt(t / 0.7f));
                    float inDrop = Mathf.Repeat(t, 0.7f) / 0.7f;
                    // slower with every piece: the walk eases off as the basket fills
                    float x = -w * 0.6f + 80f * t - 8f * t * t;
                    Walk(boss, new Vector2(x, g + 30), t * (1f - n * 0.2f));
                    Face(boss, true);
                    At(basket, new Vector2(x + 26f, g + 34));
                    if (baskets[n] != null) basket.sprite = baskets[n];
                    count.text = $"<b>{n} / 3</b>";
                    drop.enabled = n < 3 && t < 2.1f;
                    At(drop, new Vector2(x + 26f, Mathf.Lerp(g + 130f, g + 44f, inDrop * inDrop)));
                };
                break;
            }
            case EventKind.Static:
            {
                period = 3.2f;
                var boss = Put("player", 0, g + 30, 62);
                var keys = new[] { PixelArt.ClothKey(ClothType.TShirt, 3), PixelArt.ClothKey(ClothType.Shirt, 2), PixelArt.ClothKey(ClothType.Sweater, 2) };
                var start = new[] { new Vector2(-w * 0.7f, g + 10), new Vector2(w * 0.7f, g + 14), new Vector2(-w * 0.2f, g + 120) };
                var stick = new[] { new Vector2(-22, g + 34), new Vector2(22, g + 30), new Vector2(0, g + 62) };
                var clothes = new Image[3];
                for (int i = 0; i < 3; i++) clothes[i] = Put(keys[i], 0, 0, 32);
                var sparks = new Image[3];
                for (int i = 0; i < 3; i++) sparks[i] = Put("spark", 0, 0, 16);
                tick = t =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float f = Smooth(Phase(t, 0.3f + i * 0.25f, 0.8f + i * 0.25f));
                        var p = Vector2.Lerp(start[i], stick[i], f);
                        if (f >= 1f) p += new Vector2(Mathf.Sin(t * 30f + i) * 1.5f, 0f); // buzzing on the boss
                        At(clothes[i], p);
                        clothes[i].rectTransform.localRotation = Quaternion.Euler(0, 0, f < 1f ? (1f - f) * 200f : Mathf.Sin(t * 20f + i) * 6f);
                        sparks[i].enabled = f >= 1f && Mathf.Repeat(t * 5f + i * 0.33f, 1f) < 0.5f;
                        At(sparks[i], stick[i] + new Vector2(10f, 10f));
                    }
                    Face(boss, Mathf.Repeat(t, 1.6f) < 0.8f);
                };
                break;
            }
        }
    }

    /// <summary>Scale for something that pops in 'since' seconds ago (0 before).</summary>
    private static float PopScale(float since) => since <= 0f ? 0f : UIPopIn.Back(since / 0.3f);
}
