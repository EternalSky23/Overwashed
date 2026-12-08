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
    private Sprite[,] carryFrames;
    private Color? skin;
    private int[,] bobPixels;
    private Sprite[,] headFrames;
    private SpriteRenderer head;

    /// <summary>Vertical offset (local units) of the body in the current frame: walking frames dip by a pixel.</summary>
    public float BodyBob { get; private set; }

    /// <summary>Seated pose (customers on chairs). Generated from the front idle frames, see BuildSitFrame.</summary>
    public bool Sitting;
    /// <summary>Holding something in both hands: arms stop swinging, side views get an arm reaching forward.</summary>
    public bool Carrying;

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
        if (bobPixels == null) bobPixels = BuildBob();
        BodyBob = -bobPixels[dir, frame] / frames[dir, frame].pixelsPerUnit;
        if (Sitting && !moving)
        {
            if (sitFrames == null) sitFrames = new[] { BuildSitFrame(frames[0, 0]), BuildSitFrame(frames[0, 1]) };
            if (sitFrames[frame] != null) { sr.sprite = sitFrames[frame]; return; }
        }
        if (Carrying)
        {
            if (carryFrames == null) carryFrames = BuildCarryFrames();
            sr.sprite = carryFrames[dir, frame];
            ShowHead(dir != 3, dir, frame); // the held item goes under the chin, the face stays visible
            return;
        }
        ShowHead(false, 0, 0);
        sr.sprite = frames[dir, frame];
    }

    /// <summary>
    /// The head (rows 0-17 of the carry frame) drawn again above the held item, so a big cloth held in front of the
    /// body covers the chest but not the face.
    /// </summary>
    private void ShowHead(bool on, int dir, int frame)
    {
        if (!on)
        {
            if (head != null) head.enabled = false;
            return;
        }
        if (headFrames == null)
        {
            headFrames = new Sprite[4, 6];
            for (int d = 0; d < 4; d++)
                for (int f = 0; f < 6; f++)
                {
                    var px = Copy(carryFrames[d, f], out _);
                    if (px == null) return;
                    for (int row = 18; row < 32; row++)
                        for (int x = 0; x < 32; x++) Put(px, x, row, new Color32(0, 0, 0, 0));
                    headFrames[d, f] = ToSprite(px, carryFrames[d, f].pixelsPerUnit);
                }
        }
        if (head == null)
        {
            head = new GameObject("CarryHead").AddComponent<SpriteRenderer>();
            head.transform.SetParent(sr.transform, false);
        }
        head.enabled = true;
        head.sortingOrder = sr.sortingOrder + 6; // above the item and its stain / star layers (body + 2..5), below the hands
        head.sprite = headFrames[dir, frame];
    }

    // ---------------- generated poses ----------------
    // All Townsfolk sheets share one 32x32 layout (rows counted from the top):
    //   front: body 18-23 (hands at the outer columns 10-11 / 20-21, rows 21-23), belt 23, hips 24, legs 25-27, shoes 28-29
    //   side : body columns 12-19, the arm is the 2-px column 15-16 in rows 19-23

    private delegate Color32 Pixel(int x, int row);

    /// <summary>Copy a frame into an editable 32x32 buffer; returns a reader for the source.</summary>
    private static Color32[] Copy(Sprite src, out Pixel get)
    {
        var tex = Readable(src.texture);
        get = null;
        if (tex == null) return null;
        var r = src.rect;
        get = (x, row) => tex.GetPixel((int)r.x + x, (int)r.y + 31 - row);
        var px = new Color32[32 * 32];
        for (int row = 0; row < 32; row++)
            for (int x = 0; x < 32; x++) px[(31 - row) * 32 + x] = get(x, row);
        return px;
    }

    private static void Put(Color32[] px, int x, int row, Color32 c) { if (x >= 0 && x < 32 && row >= 0 && row < 32) px[(31 - row) * 32 + x] = c; }

    private static Sprite ToSprite(Color32[] px, float ppu, bool mirror = false)
    {
        if (mirror)
        {
            var m = new Color32[px.Length];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++) m[y * 32 + x] = px[y * 32 + (31 - x)];
            px = m;
        }
        var t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
    }

    private static Color32 Darker(Color32 c, float f) => new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);

    /// <summary>
    /// Seated (front view): the forearms bend forward so the hands rest on the knees, and the thighs become a
    /// wide "lap" pointing at the camera (rows 24-25). Shins and shoes stay where they are, so the feet are on the
    /// floor and the chair's seat shows on both sides of the lap.
    /// </summary>
    private Sprite BuildSitFrame(Sprite src)
    {
        var px = Copy(src, out var get);
        if (px == null) return null;
        Color32 outline = get(9, 21);
        Color32 pants = get(12, 25);
        Color32 skin = SkinColor();
        // hanging forearms -> sleeves only (the hands move to the lap)
        for (int row = 21; row <= 23; row++)
        {
            Put(px, 10, row, get(10, 20)); Put(px, 11, row, get(11, 20));
            Put(px, 20, row, get(20, 20)); Put(px, 21, row, get(21, 20));
        }
        // lap: thighs seen from the front
        for (int row = 24; row <= 25; row++)
            for (int x = 9; x <= 22; x++)
                Put(px, x, row, x == 9 || x == 22 ? outline : row == 25 && (x == 15 || x == 16) ? Darker(pants, 0.75f) : pants);
        // hands resting on the knees
        foreach (int x in new[] { 11, 12, 19, 20 }) { Put(px, x, 24, skin); }
        foreach (int x in new[] { 11, 12, 19, 20 }) { Put(px, x, 25, Darker(skin, 0.85f)); }
        return ToSprite(px, src.pixelsPerUnit);
    }

    /// <summary>
    /// Carrying, facing the camera or away: the arms stop swinging (they are copied from the idle frame) and the
    /// sprite's own hands are painted over with the sleeve, because HandCarry draws the hands under the item.
    /// Arms are columns 9-11 / 20-22, rows 19-24 in both the front and the back view.
    /// </summary>
    private Sprite BuildCarryFrontBack(Sprite src, Sprite idle)
    {
        var px = Copy(src, out var get);
        if (px == null) return null;
        Copy(idle, out var idleGet);
        Color32 skin = SkinColor();
        foreach (int x in new[] { 9, 10, 11, 20, 21, 22 })
        {
            Color32 sleeve = idleGet(x < 16 ? 10 : 21, 20);
            for (int row = 19; row <= 24; row++)
            {
                Color32 c = idleGet(x, row);
                if (row <= 23 && Same(c, skin)) c = sleeve;
                Put(px, x, row, c);
            }
        }
        return ToSprite(px, src.pixelsPerUnit);
    }

    /// <summary>
    /// Carrying, facing right: the swinging arm is removed (torso copied from the idle frame without the arm) and
    /// one arm reaches diagonally from the shoulder (15-16, 19) to the front of the body (19, 22), where HandCarry
    /// puts the hand under the item. The left-facing pose is the mirror image.
    /// </summary>
    private Sprite BuildCarrySide(Sprite src, Sprite idle)
    {
        var px = Copy(src, out var get);
        if (px == null) return null;
        Copy(idle, out var idleGet);
        Color32 skin = SkinColor();
        Color32 sleeve = idleGet(15, 20);
        // torso without the arm
        for (int row = 19; row <= 23; row++)
            for (int x = 12; x <= 19; x++)
                Put(px, x, row, x >= 13 && x <= 17 ? idleGet(13, row) : idleGet(x, row));
        // a hand swinging below the belt in some walk frames -> trousers
        Color32 pants = idleGet(13, 24);
        for (int row = 24; row <= 25; row++)
            for (int x = 11; x <= 20; x++)
                if (Same(get(x, row), skin)) Put(px, x, row, pants);
        // arm reaching forward and down
        Color32 shade = Darker(sleeve, 0.85f);
        Put(px, 15, 19, sleeve); Put(px, 16, 19, sleeve);
        Put(px, 16, 20, sleeve); Put(px, 17, 20, shade);
        Put(px, 17, 21, sleeve); Put(px, 18, 21, shade);
        Put(px, 18, 22, sleeve); Put(px, 19, 22, shade);
        return ToSprite(px, src.pixelsPerUnit);
    }

    private static bool Same(Color32 a, Color32 b) => a.a > 0 && Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 12;

    private Sprite[,] BuildCarryFrames()
    {
        var c = new Sprite[4, 6];
        for (int f = 0; f < 6; f++)
        {
            c[0, f] = BuildCarryFrontBack(frames[0, f], frames[0, 0]);
            c[3, f] = BuildCarryFrontBack(frames[3, f], frames[3, 0]);
            var right = BuildCarrySide(frames[2, f], frames[2, 0]);
            if (right == null || c[0, f] == null || c[3, f] == null) return frames;
            c[2, f] = right;
            var px = Copy(right, out _);
            c[1, f] = ToSprite(px, right.pixelsPerUnit, true);
        }
        return c;
    }

    /// <summary>How far the head is below its idle position in each frame (pixels), so held items bob with it.</summary>
    private int[,] BuildBob()
    {
        var b = new int[4, 6];
        for (int d = 0; d < 4; d++)
        {
            int top0 = TopRow(frames[d, 0]);
            for (int f = 0; f < 6; f++) b[d, f] = Mathf.Max(0, TopRow(frames[d, f]) - top0);
        }
        return b;
    }

    private static int TopRow(Sprite s)
    {
        var px = Copy(s, out var get);
        if (px == null) return 0;
        for (int row = 0; row < 32; row++)
            for (int x = 0; x < 32; x++)
                if (get(x, row).a > 0) return row;
        return 0;
    }

    /// <summary>Skin colour of the character (most common colour on the face of the first frame).</summary>
    public Color SkinColor()
    {
        if (skin.HasValue) return skin.Value;
        skin = SampleSkin();
        return skin.Value;
    }

    private Color SampleSkin()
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
    internal static Texture2D Readable(Texture2D tex)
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
