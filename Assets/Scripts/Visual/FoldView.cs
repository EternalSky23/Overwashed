using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Folding a cloth on the Pack station, drawn as real folds: the cloth picture is cut into flaps and
/// each flap flips over its fold line onto the rest (its back side, a little darker, shows once it has turned).
///  Fold 1: the left side (with the sleeve) over to the right.
///  Fold 2: the right side over to the left.
///  Fold 3: the bottom half up onto the top half.
/// The pictures after each fold are composed from the cloth's own pixels, so colours and prints carry over.
/// Works on any square cloth picture of n x n px (the generated ones are 16 x 16, the team art is larger):
/// the fold lines are at n/4, 3n/4 (left / right) and n/2 (bottom).
/// </summary>
public class FoldView : MonoBehaviour
{
    public const int Folds = 3;

    private SpriteRenderer baseR, flapR;
    private string builtFor; // the cloth's art key (type and colour)
    private Sprite[] bases;   // [k] = the cloth after k folds, minus the flap that fold k+1 lifts
    private Sprite[] flaps;   // [k] = the flap of fold k+1 (pivot on its fold line)
    private Vector2[] flapPos;
    private static readonly bool[] FlapHorizontal = { true, true, false };

    private static readonly Dictionary<string, (Sprite[] b, Sprite[] f, Vector2[] pos)> cache =
        new Dictionary<string, (Sprite[], Sprite[], Vector2[])>();

    public static FoldView Create(Transform parent)
    {
        var v = new GameObject("FoldView").AddComponent<FoldView>();
        v.transform.SetParent(parent, false);
        v.baseR = v.gameObject.AddComponent<SpriteRenderer>();
        v.flapR = new GameObject("Flap").AddComponent<SpriteRenderer>();
        v.flapR.transform.SetParent(v.transform, false);
        v.Hide();
        return v;
    }

    public void Hide()
    {
        baseR.enabled = flapR.enabled = false;
    }

    /// <summary>Draw the cloth folded to 'progress' (0 = flat, 1 = all folds done).</summary>
    public void Show(ClothBase cloth, float progress, int sorting, float pop, float squash = 1f)
    {
        if (builtFor != cloth.ArtKey) Build(cloth.ArtKey);
        transform.localScale = new Vector3(ClothBase.Size * pop, ClothBase.Size * pop * squash, 1f); // same as the cloth itself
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
        flapR.transform.localScale = FlapHorizontal[k] ? new Vector3(c, 1f, 1f) : new Vector3(1f, c, 1f);
        // the back of the cloth is in shade; while edge-on the flap is a little lifted (lighter)
        float shade = c >= 0f ? 1f : 0.8f;
        flapR.color = new Color(shade, shade, shade);
    }

    private void Build(string key)
    {
        builtFor = key;
        if (cache.TryGetValue(key, out var hit)) { bases = hit.b; flaps = hit.f; flapPos = hit.pos; return; }

        var sprite = PixelArt.Get(key);
        var tex = CharacterAnimator.Readable(sprite.texture);
        var r = sprite.textureRect;
        int n = Mathf.Min((int)r.width, (int)r.height); // the cloth pictures are square
        float ppu = sprite.pixelsPerUnit;
        var s0 = tex.GetPixels((int)r.x, (int)r.y, n, n); // index y * n + x, y from the bottom

        int left = n / 4, right = n - n / 4, half = n / 2;
        var s1 = FoldX(s0, n, 0, left - 1, left);        // left part over the line x = n/4
        var s2 = FoldX(s1, n, right, n - 1, right);      // right part over the line x = 3n/4 -> a strip n/2 wide
        var states = new[] { s0, s1, s2 };
        var flapRects = new[] { new RectInt(0, 0, left, n), new RectInt(right, 0, n - right, n), new RectInt(0, 0, n, half) };
        var pivots = new[] { new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 1f) };
        // fold lines in local units (the pivot of the cloth is its centre)
        flapPos = new[] { new Vector2((left - n / 2f) / ppu, 0f), new Vector2((right - n / 2f) / ppu, 0f), Vector2.zero };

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
                    flap[(y - fr.y) * fr.width + (x - fr.x)] = b[y * n + x];
                    b[y * n + x] = Color.clear;
                }
            bases[k] = Make(b, n, n, new Vector2(0.5f, 0.5f), ppu);
            flaps[k] = Make(flap, fr.width, fr.height, pivots[k], ppu);
        }
        cache[key] = (bases, flaps, flapPos);
    }

    /// <summary>Columns x0..x1 flipped over the vertical line 'line' (pixel edge), drawn as the back (darker).</summary>
    private static Color[] FoldX(Color[] src, int n, int x0, int x1, int line)
    {
        var dst = (Color[])src.Clone();
        for (int x = x0; x <= x1; x++)
            for (int y = 0; y < n; y++) dst[y * n + x] = Color.clear;
        for (int x = x0; x <= x1; x++)
        {
            int tx = 2 * line - 1 - x;
            if (tx < 0 || tx >= n) continue;
            for (int y = 0; y < n; y++)
            {
                var c = src[y * n + x];
                if (c.a > 0.5f) dst[y * n + tx] = Back(c);
            }
        }
        return dst;
    }

    private static Color Back(Color c) => new Color(c.r * 0.82f, c.g * 0.82f, c.b * 0.82f, c.a);

    private static Sprite Make(Color[] px, int w, int h, Vector2 pivot, float ppu)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
    }
}
