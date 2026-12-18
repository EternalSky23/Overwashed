using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Folding a cloth on the Pack station, drawn as real folds: the cloth picture is cut into flaps and
/// each flap flips over its fold line onto the rest (its back side, a little darker, shows once it has turned).
///  Fold 1: the left side (with the sleeve) over to the right.
///  Fold 2: the right side over to the left.
///  Fold 3: the bottom half up onto the top half.
/// The pictures after each fold are composed from the cloth's own pixels, so colours and prints carry over.
/// </summary>
public class FoldView : MonoBehaviour
{
    public const int Folds = 3;

    private SpriteRenderer baseR, flapR;
    private ClothType? builtFor;
    private Sprite[] bases;   // [k] = the cloth after k folds, minus the flap that fold k+1 lifts
    private Sprite[] flaps;   // [k] = the flap of fold k+1 (pivot on its fold line)
    private Vector2[] flapPos;
    private bool[] flapHorizontal;

    private const int N = 16; // the cloth pictures are 16 x 16 px
    private static readonly Dictionary<ClothType, (Sprite[] b, Sprite[] f)> cache = new Dictionary<ClothType, (Sprite[], Sprite[])>();

    public static FoldView Create(Transform parent)
    {
        var v = new GameObject("FoldView").AddComponent<FoldView>();
        v.transform.SetParent(parent, false);
        v.baseR = v.gameObject.AddComponent<SpriteRenderer>();
        v.flapR = new GameObject("Flap").AddComponent<SpriteRenderer>();
        v.flapR.transform.SetParent(v.transform, false);
        // fold lines in cloth pixels: x = 4 (left fold), x = 12 (right fold), y = 8 (bottom fold)
        v.flapPos = new[] { new Vector2((4 - N / 2f) / N, 0f), new Vector2((12 - N / 2f) / N, 0f), Vector2.zero };
        v.flapHorizontal = new[] { true, true, false };
        v.Hide();
        return v;
    }

    public void Hide()
    {
        baseR.enabled = flapR.enabled = false;
    }

    /// <summary>Draw the cloth folded to 'progress' (0 = flat, 1 = all folds done).</summary>
    public void Show(ClothBase cloth, float progress, int sorting, float pop)
    {
        if (builtFor != cloth.Type) Build(cloth.Type);
        var scale = cloth.transform.localScale;
        transform.localScale = new Vector3(scale.x * pop, scale.y * pop, 1f);
        float f = Mathf.Clamp01(progress) * Folds;
        int k = Mathf.Min(Folds - 1, (int)f);
        float t = Mathf.SmoothStep(0f, 1f, f - k);

        baseR.enabled = flapR.enabled = true;
        baseR.sprite = bases[k];
        flapR.sprite = flaps[k];
        baseR.sortingOrder = sorting;
        flapR.sortingOrder = sorting + 1;
        // the flap turns over its fold line: full width -> edge on -> mirrored on top
        float c = Mathf.Cos(t * Mathf.PI);
        flapR.transform.localPosition = flapPos[k];
        flapR.transform.localScale = flapHorizontal[k] ? new Vector3(c, 1f, 1f) : new Vector3(1f, c, 1f);
        // the back of the cloth is in shade; while edge-on the flap is a little lifted (lighter)
        float shade = c >= 0f ? 1f : 0.8f;
        flapR.color = new Color(shade, shade, shade);
    }

    private void Build(ClothType type)
    {
        builtFor = type;
        if (cache.TryGetValue(type, out var hit)) { bases = hit.b; flaps = hit.f; return; }

        var sprite = PixelArt.Get(PixelArt.ClothKey(type));
        var tex = CharacterAnimator.Readable(sprite.texture);
        var r = sprite.textureRect;
        // Normalize the full source sprite to the folding grid. Pack sprites can be cropped from larger textures.
        int width = (int)r.width, height = (int)r.height;
        var source = tex.GetPixels((int)r.x, (int)r.y, width, height);
        var s0 = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int sx = (2 * x + 1) * width / (2 * N);
                int sy = (2 * y + 1) * height / (2 * N);
                s0[y * N + x] = source[sy * width + sx];
            }

        var s1 = FoldX(s0, 0, 3, 4);   // left part over the line x = 4
        var s2 = FoldX(s1, 12, 15, 12); // right part over the line x = 12 -> an 8 px wide strip
        var states = new[] { s0, s1, s2 };
        var flapRects = new[] { new RectInt(0, 0, 4, N), new RectInt(12, 0, 4, N), new RectInt(0, 0, N, 8) };
        var pivots = new[] { new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 1f) };

        bases = new Sprite[Folds];
        flaps = new Sprite[Folds];
        for (int k = 0; k < Folds; k++)
        {
            var fr = flapRects[k];
            var b = (Color[])states[k].Clone();
            var flap = new Color[fr.width * fr.height];
            for (int y = fr.y; y < fr.y + fr.height; y++)
                for (int x = fr.x; x < fr.x + fr.width; x++)
                {
                    flap[(y - fr.y) * fr.width + (x - fr.x)] = b[y * N + x];
                    b[y * N + x] = Color.clear;
                }
            bases[k] = Make(b, N, N, new Vector2(0.5f, 0.5f));
            flaps[k] = Make(flap, fr.width, fr.height, pivots[k]);
        }
        cache[type] = (bases, flaps);
    }

    /// <summary>Columns x0..x1 flipped over the vertical line 'line' (pixel edge), drawn as the back (darker).</summary>
    private static Color[] FoldX(Color[] src, int x0, int x1, int line)
    {
        var dst = (Color[])src.Clone();
        for (int x = x0; x <= x1; x++)
            for (int y = 0; y < N; y++) dst[y * N + x] = Color.clear;
        for (int x = x0; x <= x1; x++)
        {
            int tx = 2 * line - 1 - x;
            if (tx < 0 || tx >= N) continue;
            for (int y = 0; y < N; y++)
            {
                var c = src[y * N + x];
                if (c.a > 0.5f) dst[y * N + tx] = Back(c);
            }
        }
        return dst;
    }

    private static Color Back(Color c) => new Color(c.r * 0.82f, c.g * 0.82f, c.b * 0.82f, c.a);

    private static Sprite Make(Color[] px, int w, int h, Vector2 pivot)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), pivot, N, 0, SpriteMeshType.FullRect);
    }
}
