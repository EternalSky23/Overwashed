using UnityEngine;

/// <summary>
/// 4-direction idle / walk animation from a Townsfolk sprite sheet (see ThirdPartyArt).
/// </summary>
public class CharacterAnimator : MonoBehaviour
{
    [SerializeField] private float idleFps = 2f;
    [SerializeField] private float walkFps = 8f;

    private SpriteRenderer sr;
    private Sprite[,] frames;
    private float time;
    private int lastDir;
    private Sprite[] sitFrames;

    /// <summary>Seated pose (customers on chairs). Generated from the front idle frames, see BuildSitFrame.</summary>
    public bool Sitting;

    /// <summary>Adds the animator if the sheet exists, otherwise returns null (keep the placeholder sprite).</summary>
    public static CharacterAnimator TryAttach(SpriteRenderer renderer, string character, float pixelsPerUnit)
    {
        var frames = ThirdPartyArt.TryGetCharacter(character, pixelsPerUnit);
        if (frames == null) return null;
        var anim = renderer.gameObject.AddComponent<CharacterAnimator>();
        anim.sr = renderer;
        anim.frames = frames;
        renderer.flipX = false;
        renderer.sprite = frames[0, 0];
        return anim;
    }

    /// <summary>Call every frame with the facing direction and whether the character is walking.</summary>
    public void Set(Vector2 facing, bool moving)
    {
        time += Time.deltaTime;
        int dir = lastDir;
        if (facing.sqrMagnitude > 0.0001f)
        {
            if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y)) dir = facing.x < 0f ? 1 : 2;
            else dir = facing.y > 0f ? 3 : 0;
        }
        lastDir = dir;

        int frame = moving ? 2 + (int)(time * walkFps) % 4 : (int)(time * idleFps) % 2;
        if (Sitting && !moving)
        {
            if (sitFrames == null) sitFrames = new[] { BuildSitFrame(frames[0, 0]), BuildSitFrame(frames[0, 1]) };
            if (sitFrames[frame] != null) { sr.sprite = sitFrames[frame]; return; }
        }
        sr.sprite = frames[dir, frame];
    }

    /// <summary>
    /// Seated pose made from a 32x32 front frame (all Townsfolk sheets share one layout: body rows 18-23,
    /// belt 23, hips 24, legs 25-27, shoes 28-29, rows counted from the top):
    /// the upper body moves down 2 px, the thighs become one wide "lap" row pointing at the camera,
    /// then the shins and shoes hang down in front of the seat.
    /// </summary>
    private static Sprite BuildSitFrame(Sprite src)
    {
        var tex = Readable(src.texture);
        if (tex == null) return null;
        var r = src.rect;
        Color32 Get(int x, int row) => tex.GetPixel((int)r.x + x, (int)r.y + 31 - row);
        var px = new Color32[32 * 32];
        void Put(int x, int row, Color32 c) { if (row >= 0 && row < 32) px[(31 - row) * 32 + x] = c; }

        for (int row = 0; row <= 24; row++)          // head, body, hips -> 2 rows lower
            for (int x = 0; x < 32; x++) Put(x, row + 2, Get(x, row));

        var outline = Get(9, 23);                    // left edge of the body is outline
        Color32 pants = Get(12, 25);
        for (int x = 9; x <= 22; x++)                // lap: thighs seen from the front
        {
            Color32 c = Get(x, 26);
            bool solid = c.a > 200 && c.r + c.g + c.b > 140;
            Put(x, 27, x == 9 || x == 22 ? outline : solid ? c : pants);
        }
        for (int x = 0; x < 32; x++)
        {
            Put(x, 28, Get(x, 27));                  // shins
            Put(x, 29, Get(x, 29));                  // shoes
            Put(x, 30, Get(x, 30));                  // outline under the shoes
        }

        var t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    /// <summary>Skin colour of the character (most common colour on the face of the first frame).</summary>
    public Color SkinColor()
    {
        var fallback = new Color(0.96f, 0.78f, 0.62f);
        var sp = frames[0, 0];
        var tex = Readable(sp.texture);
        if (tex == null) return fallback;
        var r = sp.rect;
        var counts = new System.Collections.Generic.Dictionary<Color32, int>();
        Color32 best = fallback;
        int bestN = 0;
        // face area: middle of the head, rows 12-15 from the top of the 32 px frame
        for (int py = 12; py <= 15; py++)
            for (int px = 12; px <= 19; px++)
            {
                Color32 c = tex.GetPixel((int)r.x + px, (int)r.y + 31 - py);
                if (c.a < 250 || c.r + c.g + c.b < 120) continue; // skip outline / eyes
                counts.TryGetValue(c, out int n);
                counts[c] = ++n;
                if (n > bestN) { bestN = n; best = c; }
            }
        return bestN > 0 ? (Color)best : fallback;
    }

    private static readonly System.Collections.Generic.Dictionary<Texture2D, Texture2D> readableCopies =
        new System.Collections.Generic.Dictionary<Texture2D, Texture2D>();

    /// <summary>The sheets are imported without Read/Write, so copy them through a RenderTexture once.</summary>
    private static Texture2D Readable(Texture2D tex)
    {
        if (tex == null) return null;
        if (tex.isReadable) return tex;
        if (readableCopies.TryGetValue(tex, out var copy)) return copy;
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        readableCopies[tex] = copy;
        return copy;
    }
}
