using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Optional pixel art that replaces the generated placeholders (PixelArt).
/// Third-party packs, NOT in git (the licenses forbid redistributing the files), under Assets/ThirdParty/Resources/Art/:
///   Art/Townsfolk/sheets/*.png   - "Pixel Townsfolk" by Anemon Creative (32x32 frames, 6 cols x 4 rows)
///   Art/Icons/PNG/32x32/...      - "Pixel Bathroom & Laundry Icons" by reodesuxz
/// Team-made art by joy (in git), under Assets/Resources/Art/:
///   Art/Overwashed/*.png         - 4 frames of 128x128 in a 512x128 sheet: machines, rack, iron, stains, clothes
/// When a file is missing the generated placeholder art (PixelArt) is used instead.
/// Turn it all off with GameBootstrap > Use Third Party Art.
/// </summary>
public static class ThirdPartyArt
{
    public static bool Enabled = true;

    private const string Root = "Art/";

    // PixelArt key -> (icon path, size in world units)
    private static readonly Dictionary<string, (string path, float size)> IconMap = new Dictionary<string, (string, float)>
    {
        { "washer", ("Icons/PNG/32x32/laundry/washing_machine", 1.7f) },
        { "dryer", ("Icons/PNG/32x32/laundry/dryer", 1.7f) },
        { "iron", ("Icons/PNG/32x32/laundry/ironing_board", 1.75f) },
        { "trash", ("Icons/PNG/32x32/bath/trash_bin", 1.15f) },
    };

    // PixelArt key -> team sheet: file, width in world units, opaque width (px) and opaque centre (px, from the
    // top-left) of frame 0, ping-pong playback
    private static readonly Dictionary<string, (string file, float width, float opaque, float cx, float cy, bool pingPong)> AnimMap =
        new Dictionary<string, (string, float, float, float, float, bool)>
    {
        { "washer", ("washer", 1.4f, 95f, 63.5f, 63.5f, false) },
        { "dryer", ("dryer", 1.3f, 88f, 63.5f, 63.5f, false) },
        { "handwash", ("washbasin", 1.6f, 116f, 63.5f, 79f, false) },
        { "iron", ("ironing_board", 2.0f, 116f, 63.5f, 80f, true) },
        { "rack", ("drying_rack", 2.1f, 116f, 63.5f, 83f, false) },
        { "stain_sauce", ("stain_sauce", 0.75f, 116f, 63.5f, 63.5f, false) },
        { "stain_grease", ("stain_grease", 0.75f, 116f, 63.5f, 63.5f, false) },
        { "stain_mud", ("stain_mud", 0.75f, 116f, 63.5f, 63.5f, false) },
        { "stain_grass", ("stain_grass", 0.75f, 116f, 63.5f, 63.5f, false) },
    };
    private static readonly Dictionary<string, Sprite[]> animCache = new Dictionary<string, Sprite[]>();

    // PixelArt cloth key -> team cloth sheet (joy's garment-four-styles: 4 colours of each; "button_down" is the shirt).
    // "cloth_tshirt" is colour 0, "cloth_tshirt_c1".."_c3" the others (ClothBase.ColorIndex, random per cloth).
    // The folded variants (cloth_*_folded) stay generated, in the main colour of the sheet (PixelArt).
    private static readonly Dictionary<string, string> ClothMap = new Dictionary<string, string>
    {
        { "cloth_tshirt", "garments/t_shirt_bright_red" },
        { "cloth_tshirt_c1", "garments/t_shirt_royal_blue" },
        { "cloth_tshirt_c2", "garments/t_shirt_sunny_yellow" },
        { "cloth_tshirt_c3", "garments/t_shirt_emerald" },
        { "cloth_shirt", "garments/button_down_light_blue" },
        { "cloth_shirt_c1", "garments/button_down_white" },
        { "cloth_shirt_c2", "garments/button_down_pale_pink" },
        { "cloth_shirt_c3", "garments/button_down_navy" },
        { "cloth_sweater", "garments/sweater_forest_green" },
        { "cloth_sweater_c1", "garments/sweater_berry" },
        { "cloth_sweater_c2", "garments/sweater_oatmeal" },
        { "cloth_sweater_c3", "garments/sweater_heather_gray" },
        { "cloth_suit", "garments/suit_dark_navy" },
        { "cloth_suit_c1", "garments/suit_black" },
        { "cloth_suit_c2", "garments/suit_burgundy" },
        { "cloth_suit_c3", "garments/suit_white" },
    };
    private static readonly Dictionary<string, Sprite> clothCache = new Dictionary<string, Sprite>();

    /// <summary>A cloth from the team sheets: frame 0, cropped to the opaque area of all four frames and centred
    /// in a square canvas that is 1 unit wide, like the generated 16 x 16 clothes (FoldView folds any square).
    /// Null when there is no team art for the key.</summary>
    private static Sprite TryGetCloth(string key)
    {
        if (!ClothMap.TryGetValue(key, out var file)) return null;
        if (clothCache.TryGetValue(key, out var cached)) return cached;
        Sprite sprite = null;
        var tex = LoadTexture("Overwashed/" + file);
        if (tex != null && tex.width >= 512 && tex.height >= 128)
        {
            var src = CharacterAnimator.Readable(tex);
            int y0 = src.height - 128;
            // opaque box over all four frames (rows from the bottom), so a later animation keeps the same size
            int bx0 = 128, bx1 = -1, by0 = 128, by1 = -1;
            for (int f = 0; f < 4; f++)
            {
                var px = src.GetPixels(f * 128, y0, 128, 128);
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        if (px[y * 128 + x].a <= 0.5f) continue;
                        bx0 = Mathf.Min(bx0, x); bx1 = Mathf.Max(bx1, x);
                        by0 = Mathf.Min(by0, y); by1 = Mathf.Max(by1, y);
                    }
            }
            if (bx1 >= bx0)
            {
                int w = bx1 - bx0 + 1, h = by1 - by0 + 1;
                int n = Mathf.Max(w, h) + 4; // a little margin, like the generated clothes' outline
                if (n % 4 != 0) n += 4 - n % 4; // FoldView folds at n/4, 3n/4 and n/2
                var frame0 = src.GetPixels(bx0, y0 + by0, w, h);
                var canvas = new Color[n * n];
                int ox = (n - w) / 2, oy = (n - h) / 2;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) canvas[(oy + y) * n + ox + x] = frame0[y * w + x];
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels(canvas);
                t.Apply(); // stays readable: the faded-cloth silhouette and the fold reuse the pixels
                sprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            }
        }
        clothCache[key] = sprite;
        return sprite;
    }

    // the porthole of the washer / dryer sheets (frame px from the top-left: centre and radii, measured on the
    // sheets). The laundry painted in it is cleared, so the machine is empty until a real cloth goes in.
    private static readonly Dictionary<string, (float cx, float cy, float rx, float ry)> Drums =
        new Dictionary<string, (float, float, float, float)>
    {
        { "washer", (60.5f, 76f, 25.5f, 27f) },
        { "dryer", (61f, 68.5f, 23f, 24.5f) },
    };
    private static readonly Dictionary<string, (Vector2 center, float radius, Sprite glass)> drumCache =
        new Dictionary<string, (Vector2, float, Sprite)>();

    /// <summary>Drum of a machine sheet: centre (local units from the sprite pivot), radius and a glass
    /// highlight sprite (same pivot) to draw over the cloth inside. False when the sheet is not used.</summary>
    public static bool TryGetDrum(string key, out Vector2 center, out float radius, out Sprite glass)
    {
        center = Vector2.zero; radius = 0f; glass = null;
        if (TryGetAnim(key) == null || !drumCache.TryGetValue(key, out var d)) return false;
        center = d.center; radius = d.radius; glass = d.glass;
        return true;
    }

    // ---- one bundle of laundry tumbling in the drum, cut out of the washer sheet ----
    // The sheet paints crumpled clothes as soft blobs; the red one appears in all four frames with a different
    // shape each time. Those four shapes (with their shading) become the frames of a single tumbling bundle,
    // recoloured to the cloth that is actually inside.
    private static List<(int w, int h, float[] shade)> blobShapes;
    private static readonly Dictionary<string, Sprite[]> blobCache = new Dictionary<string, Sprite[]>();

    private static List<(int w, int h, float[] shade)> BlobShapes()
    {
        if (blobShapes != null) return blobShapes;
        blobShapes = new List<(int, int, float[])>();
        var tex = LoadTexture("Overwashed/washer");
        if (tex == null || tex.width < 512) return blobShapes;
        var src = CharacterAnimator.Readable(tex);
        var dr = Drums["washer"];
        for (int f = 0; f < 4; f++)
        {
            var px = src.GetPixels(f * 128, src.height - 128, 128, 128);
            Color At(int x, int fy) => px[(127 - fy) * 128 + x];
            bool Red(int x, int fy)
            {
                if (x < 0 || x >= 128 || fy < 0 || fy >= 128) return false;
                float dx = (x + 0.5f - dr.cx) / dr.rx, dy = (fy + 0.5f - dr.cy) / dr.ry;
                if (dx * dx + dy * dy > 1.1f) return false;
                var c = At(x, fy);
                return c.a > 0.5f && c.r > 0.45f && c.r > c.g + 0.22f && c.r > c.b + 0.22f;
            }
            // largest red patch = the red bundle of this frame
            var seen = new bool[128 * 128];
            List<Vector2Int> best = null;
            for (int fy = 0; fy < 128; fy++)
                for (int x = 0; x < 128; x++)
                {
                    if (seen[fy * 128 + x] || !Red(x, fy)) continue;
                    var pts = new List<Vector2Int>();
                    var stack = new Stack<Vector2Int>();
                    stack.Push(new Vector2Int(x, fy));
                    seen[fy * 128 + x] = true;
                    while (stack.Count > 0)
                    {
                        var q = stack.Pop();
                        pts.Add(q);
                        foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                        {
                            var nq = q + d;
                            if (nq.x < 0 || nq.x >= 128 || nq.y < 0 || nq.y >= 128 || seen[nq.y * 128 + nq.x] || !Red(nq.x, nq.y)) continue;
                            seen[nq.y * 128 + nq.x] = true;
                            stack.Push(nq);
                        }
                    }
                    if (best == null || pts.Count > best.Count) best = pts;
                }
            if (best == null || best.Count < 40) continue;
            int x0 = 128, x1 = 0, y0 = 128, y1 = 0;
            var lums = new List<float>();
            foreach (var q in best)
            {
                x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y);
                lums.Add(At(q.x, q.y).r);
            }
            lums.Sort();
            float mid = Mathf.Max(0.05f, lums[lums.Count / 2]);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            var shade = new float[w * h]; // 0 = empty, else brightness relative to the bundle's middle tone
            foreach (var q in best) shade[(y1 - q.y) * w + (q.x - x0)] = Mathf.Clamp(At(q.x, q.y).r / mid, 0.55f, 1.2f);
            blobShapes.Add((w, h, shade));
        }
        return blobShapes;
    }

    /// <summary>Frames of one bundle of laundry in the given colour (null without the team sheets).</summary>
    public static Sprite[] LaundryBlob(Color tint, float ppu)
    {
        if (!Enabled) return null;
        var shapes = BlobShapes();
        if (shapes.Count == 0) return null;
        string key = ColorUtility.ToHtmlStringRGB(tint) + "@" + ppu.ToString("0.0");
        if (blobCache.TryGetValue(key, out var cached)) return cached;
        var frames = new Sprite[shapes.Count];
        for (int i = 0; i < shapes.Count; i++)
        {
            var (w, h, shade) = shapes[i];
            var c = new Color[w * h];
            for (int j = 0; j < c.Length; j++)
            {
                if (shade[j] <= 0f) continue;
                float k = shade[j];
                var col = k <= 1f ? Color.Lerp(tint * 0.55f, tint, (k - 0.55f) / 0.45f) : Color.Lerp(tint, Color.white, (k - 1f) * 1.5f);
                col.a = 1f;
                c[j] = col;
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(c); // shade rows are stored top first, textures bottom first
            var flipped = new Color[w * h];
            for (int y = 0; y < h; y++) System.Array.Copy(c, y * w, flipped, (h - 1 - y) * w, w);
            t.SetPixels(flipped);
            t.Apply();
            frames[i] = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }
        blobCache[key] = frames;
        return frames;
    }

    /// <summary>Main colour of a sprite: its most common opaque colour that is not an outline.</summary>
    public static Color MainColor(Sprite sprite)
    {
        if (sprite == null) return Color.white;
        var tex = CharacterAnimator.Readable(sprite.texture);
        var r = sprite.textureRect;
        var px = tex.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
        var count = new Dictionary<Color32, int>();
        foreach (var p in px)
        {
            if (p.a < 0.5f || p.r + p.g + p.b < 0.45f) continue;
            Color32 k = p;
            count.TryGetValue(k, out int n);
            count[k] = n + 1;
        }
        Color best = Color.white; int bestN = -1;
        foreach (var kv in count) if (kv.Value > bestN) { bestN = kv.Value; best = kv.Key; }
        // a very dark cloth would vanish in the dark drum: lift it a little
        float lum = best.r * 0.3f + best.g * 0.59f + best.b * 0.11f;
        if (lum < 0.3f) best = Color.Lerp(best, Color.white, 0.3f - lum);
        best.a = 1f;
        return best;
    }

    // ---- double-deck basket: the team's woven basket, carried in both hands ----
    private static readonly string[] BasketFiles = { "basket_empty", "basket_light", "basket_half", "basket_full" };
    private static readonly Dictionary<int, Sprite[]> basketCache = new Dictionary<int, Sprite[]>();
    /// <summary>Width of the basket in world units (a bit wider than a cloth).</summary>
    public const float BasketWidth = 0.8f;

    /// <summary>The basket's four animation frames for 0, 1, 2 or 3 clothes in it (empty / light / half / full),
    /// cropped to their opaque area (the same box for all four frames, bottom-centre pivot). Null without the art.</summary>
    public static Sprite[] Basket(int clothes)
    {
        int fill = Mathf.Clamp(clothes, 0, BasketFiles.Length - 1);
        if (!Enabled) return null;
        if (basketCache.TryGetValue(fill, out var cached)) return cached;
        Sprite[] frames = null;
        var tex = LoadTexture("Overwashed/" + BasketFiles[fill]);
        if (tex != null && tex.width >= 512 && tex.height >= 128)
        {
            var src = CharacterAnimator.Readable(tex);
            int y0 = src.height - 128;
            int bx0 = 128, bx1 = -1, by0 = 128, by1 = -1;
            var all = new Color[4][];
            for (int f = 0; f < 4; f++)
            {
                all[f] = src.GetPixels(f * 128, y0, 128, 128);
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        if (all[f][y * 128 + x].a <= 0.5f) continue;
                        bx0 = Mathf.Min(bx0, x); bx1 = Mathf.Max(bx1, x);
                        by0 = Mathf.Min(by0, y); by1 = Mathf.Max(by1, y);
                    }
            }
            if (bx1 >= bx0)
            {
                int w = bx1 - bx0 + 1, h = by1 - by0 + 1;
                float ppu = w / BasketWidth;
                frames = new Sprite[4];
                for (int f = 0; f < 4; f++)
                {
                    var crop = new Color[w * h];
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++) crop[y * w + x] = all[f][(by0 + y) * 128 + bx0 + x];
                    var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    t.SetPixels(crop);
                    t.Apply(); // stays readable: HandCarry finds the bottom corners for the hands
                    frames[f] = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
                }
            }
        }
        basketCache[fill] = frames;
        return frames;
    }

    // ---- drying rack: clothes hang from the top bar, held by the clothespins ----
    // frame px (from the top-left), measured on the sheet: the two pins, the bar rows
    private static readonly RectInt[] RackPinRects = { new RectInt(43, 28, 16, 28), new RectInt(78, 28, 16, 28) };
    private const int RackBarTop = 39, RackBarBottom = 49, RackBarSample = 68;
    /// <summary>The sheet's rack holds two clothes; it is made longer by repeating a plain column of its bars
    /// (between the posts, both bars are the same from x 34 to 95) so it holds RackSlots.</summary>
    public const int RackSlots = 4;
    private const int RackExtra = 92, RackStretchAt = 64;
    /// <summary>Hanging spots (px in the stretched frame): x of the first pin, the step, the y of a cloth's top edge.</summary>
    private const float RackFirstHang = 46f, RackHangStep = 44f, RackHangTop = 41f;
    private static Sprite[] rackPins;
    private static Vector2 rackOrigin;
    private static float rackPpu;

    // the clothesline (team art, clotheslines/still/long.png: 256 x 96, the rope spans 192 px between the posts)

    // joy's drying rack (Art/Overwashed/drying_rack_frame.png, 256x128, from the long-counters set): a long frame
    // with four hanging places, each with two clothespins drawn on the bar. Used instead of the clothesline.
    private const string FrameFile = "drying_rack_frame";
    private static readonly float[] FrameSlotX = { 47f, 101f, 155f, 209f }; // slotCentersPx in its slots.json
    private const float FrameBarTop = 45f;   // the bar is rows 44-53: clothes hang from just under its top
    private const int FramePinTop = 34, FramePinBottom = 56, FramePinHalf = 10; // pins: slot x +-10
    private const float FramePinMid = (FramePinTop + FramePinBottom) * 0.5f;
    private static bool frameRack;
    // drawn instead of the rack frame, at the same pixel size as the rack sheet
    private const string LineFile = "clothesline_long";
    private const float LineRopeLeft = 32f, LineRopeSpan = 192f, LineRopeFallback = 36f;
    /// <summary>How far the rack's legs reach below its pivot (frame px), so the clothesline stands the same way.</summary>
    private const float RackLegsBelowPivot = 39f; // the sheet's legs end at row 121, its pivot is row 83
    private static int[] lineTop;      // per column: first opaque row from the top (the rope / post top), -1 none
    private static float lineOpaquePx; // opaque width of the clothesline

    /// <summary>Clothespin sprites (pivot at their centre; use [i % length]), or null without the team rack.</summary>
    public static Sprite[] RackPins() => TryGetAnim("rack") != null ? rackPins : null;

    /// <summary>Width of the (stretched) rack art in units, or 0 without the team rack.</summary>
    public static float RackWidth() => TryGetAnim("rack") == null ? 0f : frameRack || lineTop != null ? lineOpaquePx / rackPpu : (116f + RackExtra) / rackPpu;

    private static float RackHangX(int i) => frameRack ? FrameSlotX[i % FrameSlotX.Length] : lineTop != null ? LineRopeLeft + LineRopeSpan * (i + 0.5f) / RackSlots : RackFirstHang + i * RackHangStep;

    /// <summary>Top of the rope at slot i (frame px from the top), or the rack's bar.</summary>
    private static float HangTop(int i)
    {
        if (frameRack) return FrameBarTop;
        if (lineTop == null) return RackHangTop;
        int x = Mathf.Clamp(Mathf.RoundToInt(RackHangX(i)), 0, lineTop.Length - 1);
        return (lineTop[x] >= 0 ? lineTop[x] : LineRopeFallback) + 1f;
    }

    /// <summary>Where cloth i hangs (local units from the rack pivot): x of the pin and y of the cloth's top edge.</summary>
    public static Vector2 RackHang(int i) =>
        new Vector2((RackHangX(i) - rackOrigin.x) / rackPpu, -(HangTop(i) - rackOrigin.y) / rackPpu);

    /// <summary>Centre of pin i (local units) when it holds cloth i.</summary>
    public static Vector2 RackPinPos(int i)
    {
        var r = RackPinRects[i % RackPinRects.Length];
        float y = frameRack ? FramePinMid : lineTop != null ? HangTop(i) + 1f : r.y + r.height * 0.5f; // on the rope: just under its top
        return new Vector2((RackHangX(i) - rackOrigin.x) / rackPpu, -(y - rackOrigin.y) / rackPpu);
    }

    private static Sprite RackWithoutPins(Texture2D tex, Vector2 pivot, float ppu, (float cx, float cy) origin)
    {
        var src = CharacterAnimator.Readable(tex);
        var px = src.GetPixels(0, src.height - 128, 128, 128);
        Color Get(int x, int fy) => px[(127 - fy) * 128 + x];
        void Put(Color[] a, int w, int x, int fy, Color c) => a[(127 - fy) * w + x] = c;
        rackOrigin = new Vector2(origin.cx + RackExtra * 0.5f, origin.cy); // the stretch is centred
        rackPpu = ppu;
        rackPins = new Sprite[RackPinRects.Length];
        for (int i = 0; i < RackPinRects.Length; i++)
        {
            var r = RackPinRects[i];
            // cut the pin out (only its own pixels: yellow, its outline and highlight), then patch the bar behind it
            var pin = new Color[r.width * r.height];
            for (int fy = r.y; fy < r.y + r.height; fy++)
                for (int x = r.x; x < r.x + r.width; x++)
                {
                    var c = Get(x, fy);
                    bool onBar = fy >= RackBarTop && fy <= RackBarBottom;
                    if (c.a > 0.1f && !(onBar && IsBarPixel(c, Get(RackBarSample, fy))))
                        pin[(r.y + r.height - 1 - fy) * r.width + (x - r.x)] = c;
                    Put(px, 128, x, fy, onBar ? Get(RackBarSample, fy) : Color.clear);
                }
            var pt = new Texture2D(r.width, r.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            pt.SetPixels(pin);
            pt.Apply();
            rackPins[i] = Sprite.Create(pt, new Rect(0, 0, r.width, r.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }
        // joy's long drying rack, when it is there: the frame as drawn, its clothespins cut out as sprites that go
        // over the clothes (the frame keeps them too, hidden under the cloth)
        frameRack = false;
        var frame = LoadTexture("Overwashed/" + FrameFile);
        if (frame != null && frame.width >= 200)
        {
            var fs = CharacterAnimator.Readable(frame);
            int fw = fs.width, fh = fs.height;
            var fp = fs.GetPixels(0, 0, fw, fh); // rows from the bottom
            Color At(int x, int fy) => fp[(fh - 1 - fy) * fw + x];
            int fx0 = fw, fx1 = -1, fbottom = 0;
            for (int x = 0; x < fw; x++)
                for (int fy = 0; fy < fh; fy++)
                    if (At(x, fy).a > 0.5f) { fx0 = Mathf.Min(fx0, x); fx1 = Mathf.Max(fx1, x); fbottom = Mathf.Max(fbottom, fy); }
            lineOpaquePx = Mathf.Max(1, fx1 - fx0 + 1);
            rackOrigin = new Vector2(fw * 0.5f, fbottom + 1 - RackLegsBelowPivot); // legs stand where the old ones did
            rackPpu = ppu;
            frameRack = true;
            lineTop = null;
            // a pin is a column that sticks out above the bar (row 40): cut those columns, whole, around each slot
            int pw = FramePinHalf * 2 + 1, ph = FramePinBottom - FramePinTop + 1;
            rackPins = new Sprite[FrameSlotX.Length];
            for (int i = 0; i < FrameSlotX.Length; i++)
            {
                int x0 = Mathf.RoundToInt(FrameSlotX[i]) - FramePinHalf;
                var pinPx = new Color[pw * ph];
                for (int x = 0; x < pw; x++)
                {
                    int sx = Mathf.Clamp(x0 + x, 0, fw - 1);
                    if (At(sx, 40).a <= 0.5f) continue;
                    for (int y = 0; y < ph; y++) pinPx[(ph - 1 - y) * pw + x] = At(sx, FramePinTop + y);
                }
                var pt = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                pt.SetPixels(pinPx); pt.Apply();
                rackPins[i] = Sprite.Create(pt, new Rect(0, 0, pw, ph), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            }
            var ft = new Texture2D(fw, fh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            ft.SetPixels(fp); ft.Apply();
            return Sprite.Create(ft, new Rect(0, 0, fw, fh), new Vector2(0.5f, 1f - rackOrigin.y / fh), ppu, 0, SpriteMeshType.FullRect);
        }

        // the team's clothesline (two wooden posts and a rope) instead of the rack frame, when it is there:
        // the clothes hang on the rope, the rack's clothespins hold them
        var line = LoadTexture("Overwashed/" + LineFile);
        if (line != null && line.width >= 128)
        {
            var ls = CharacterAnimator.Readable(line);
            int lw = ls.width, lh = ls.height;
            var lp = ls.GetPixels(0, 0, lw, lh); // rows from the bottom
            lineTop = new int[lw];
            int ox0 = lw, ox1 = -1, bottom = 0;
            for (int x = 0; x < lw; x++)
            {
                lineTop[x] = -1;
                for (int fy = 0; fy < lh; fy++)
                {
                    if (lp[(lh - 1 - fy) * lw + x].a <= 0.5f) continue;
                    if (lineTop[x] < 0) lineTop[x] = fy;
                    ox0 = Mathf.Min(ox0, x); ox1 = Mathf.Max(ox1, x);
                    bottom = Mathf.Max(bottom, fy);
                }
            }
            lineOpaquePx = Mathf.Max(1, ox1 - ox0 + 1);
            // the posts stand where the rack's legs stood: the same distance from the bottom to the pivot
            rackOrigin = new Vector2(lw * 0.5f, bottom + 1 - RackLegsBelowPivot);
            var lt = new Texture2D(lw, lh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            lt.SetPixels(lp);
            lt.Apply();
            return Sprite.Create(lt, new Rect(0, 0, lw, lh), new Vector2(0.5f, 1f - rackOrigin.y / lh), ppu, 0, SpriteMeshType.FullRect);
        }
        lineTop = null;

        // longer: left part, then the plain bar column repeated, then the right part
        int w = 128 + RackExtra;
        var wide = new Color[w * 128];
        for (int fy = 0; fy < 128; fy++)
            for (int x = 0; x < w; x++)
            {
                int sx = x < RackStretchAt ? x : x < RackStretchAt + RackExtra ? RackBarSample : x - RackExtra;
                Put(wide, w, x, fy, Get(sx, fy));
            }
        var t = new Texture2D(w, 128, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(wide);
        t.Apply();
        var wpivot = new Vector2(rackOrigin.x / w, pivot.y);
        return Sprite.Create(t, new Rect(0, 0, w, 128), wpivot, ppu, 0, SpriteMeshType.FullRect);
    }

    private static bool IsBarPixel(Color c, Color bar) =>
        Mathf.Abs(c.r - bar.r) + Mathf.Abs(c.g - bar.g) + Mathf.Abs(c.b - bar.b) < 0.12f;

    // ---- hand wash basin: the water surface drawn over the cloth, so the cloth looks submerged ----
    // the water of the basin sheet (frame px from the top-left): centre and radii, measured on the sheet
    private const float BasinCx = 63f, BasinCy = 69.5f, BasinRx = 47f, BasinRy = 20f;
    private static Sprite[] basinWater;

    /// <summary>Water surface of each basin frame (semi-transparent water, ripples and glints opaque), same
    /// pivot as the frames. Null without the team sheet.</summary>
    public static Sprite[] BasinWater()
    {
        if (basinWater != null) return basinWater;
        var frames = TryGetAnim("handwash");
        if (frames == null) return null;
        var src = CharacterAnimator.Readable(frames[0].texture);
        var e = AnimMap["handwash"];
        basinWater = new Sprite[4];
        for (int f = 0; f < 4; f++)
        {
            var px = src.GetPixels(f * 128, src.height - 128, 128, 128);
            var o = new Color[128 * 128];
            for (int fy = 0; fy < 128; fy++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x + 0.5f - BasinCx) / BasinRx, dy = (fy + 0.5f - BasinCy) / BasinRy;
                    if (dx * dx + dy * dy > 1f) continue;
                    var c = px[(127 - fy) * 128 + x];
                    if (c.a < 0.5f || c.r + c.g + c.b < 0.8f) continue; // the dark rim stays behind
                    bool deepBlue = c.b > 0.6f && c.r < 0.32f && c.g < 0.67f;
                    c.a = deepBlue ? 0.5f : 0.95f; // ripples and glints sit on top of the cloth
                    o[(127 - fy) * 128 + x] = c;
                }
            var t = new Texture2D(128, 128, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(o);
            t.Apply();
            basinWater[f] = Sprite.Create(t, new Rect(0, 0, 128, 128), frames[0].pivot / 128f, e.opaque / e.width, 0, SpriteMeshType.FullRect);
        }
        return basinWater;
    }

    /// <summary>Water centre (local units from the basin pivot) and radii.</summary>
    public static (Vector2 center, Vector2 radii) BasinWaterArea()
    {
        var e = AnimMap["handwash"];
        float ppu = e.opaque / e.width;
        return (new Vector2((BasinCx - e.cx) / ppu, -(BasinCy - e.cy) / ppu), new Vector2(BasinRx / ppu, BasinRy / ppu));
    }

    // ---- ironing board: the cloth lies on the board, the iron is a separate sprite ----
    // frame px (from the top-left), measured on the sheet. Frame 0 has the iron at the left end, frame 3 at the
    // right end, so the left half of frame 3 + the right half of frame 0 is the bare board.
    private static readonly (int y0, int y1, int x0, int x1)[] IronRows =
        { (31, 42, 16, 49), (43, 45, 13, 49), (46, 53, 10, 48), (54, 62, 7, 52) };
    private const float BoardTopCx = 73f, BoardTopCy = 60f; // right of the resting iron
    private static Sprite ironSprite;
    private static Vector2 ironRest, boardTop;

    /// <summary>The iron (pivot at its centre), its resting spot and the middle of the board top (local units
    /// from the board pivot). False without the team sheet.</summary>
    public static bool TryGetIron(out Sprite iron, out Vector2 rest, out Vector2 top)
    {
        iron = null; rest = top = Vector2.zero;
        if (TryGetAnim("iron") == null || ironSprite == null) return false;
        iron = ironSprite; rest = ironRest; top = boardTop;
        return true;
    }

    private static Sprite BoardWithoutIron(Texture2D tex, Vector2 pivot, float ppu, (float cx, float cy) origin)
    {
        var src = CharacterAnimator.Readable(tex);
        var f0 = src.GetPixels(0, src.height - 128, 128, 128);
        var f3 = src.GetPixels(3 * 128, src.height - 128, 128, 128);
        int I(int x, int fy) => (127 - fy) * 128 + x;

        // the iron of frame 0
        int ix0 = 128, ix1 = 0, iy0 = 128, iy1 = 0;
        foreach (var r in IronRows) { ix0 = Mathf.Min(ix0, r.x0); ix1 = Mathf.Max(ix1, r.x1); iy0 = Mathf.Min(iy0, r.y0); iy1 = Mathf.Max(iy1, r.y1); }
        int w = ix1 - ix0 + 1, h = iy1 - iy0 + 1;
        var iron = new Color[w * h];
        foreach (var r in IronRows)
            for (int fy = r.y0; fy <= r.y1; fy++)
                for (int x = r.x0; x <= r.x1; x++)
                {
                    var c = f0[I(x, fy)];
                    if (c.a > 0.5f) iron[(iy1 - fy) * w + (x - ix0)] = c;
                }
        var it = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        it.SetPixels(iron);
        it.Apply();
        ironSprite = Sprite.Create(it, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        ironRest = new Vector2((ix0 + w * 0.5f - origin.cx) / ppu, -(iy0 + h * 0.5f - origin.cy) / ppu);
        boardTop = new Vector2((BoardTopCx - origin.cx) / ppu, -(BoardTopCy - origin.cy) / ppu);

        // bare board
        var board = new Color[128 * 128];
        for (int fy = 0; fy < 128; fy++)
            for (int x = 0; x < 128; x++)
                board[I(x, fy)] = x < 64 ? f3[I(x, fy)] : f0[I(x, fy)];
        var bt = new Texture2D(128, 128, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        bt.SetPixels(board);
        bt.Apply();
        return Sprite.Create(bt, new Rect(0, 0, 128, 128), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    /// <summary>Pixels per unit of a team sheet (to draw extra parts at the same pixel size).</summary>
    public static float SheetPpu(string key) => AnimMap.TryGetValue(key, out var e) ? e.opaque / e.width : 64f;

    /// <summary>Frame 0 with an empty drum (dark inside), plus the glass highlight as its own sprite.</summary>
    private static Sprite EmptyDrum(string key, Texture2D tex, Vector2 pivot, float ppu, (float cx, float cy) origin)
    {
        var src = CharacterAnimator.Readable(tex);
        var dr = Drums[key];
        int y0 = src.height - 128;
        var px = src.GetPixels(0, y0, 128, 128); // row 0 = bottom of the frame
        float Dist(int x, int fy) // fy counted from the top
        {
            float dx = (x + 0.5f - dr.cx) / dr.rx, dy = (fy + 0.5f - dr.cy) / dr.ry;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
        // colour of the drum inside = average of its dark pixels
        Color sum = Color.clear; int n = 0;
        for (int fy = 0; fy < 128; fy++)
            for (int x = 0; x < 128; x++)
            {
                if (Dist(x, fy) > 1f) continue;
                var c = px[(127 - fy) * 128 + x];
                if (c.r + c.g + c.b < 0.8f) { sum += c; n++; }
            }
        Color inside = n > 0 ? sum / n : new Color(0.12f, 0.16f, 0.25f);
        inside.a = 1f;
        Color deep = Color.Lerp(inside, Color.black, 0.25f);

        var glassPx = new Color[128 * 128];
        var white = new Color(1f, 1f, 1f, 0.55f);
        for (int fy = 0; fy < 128; fy++)
            for (int x = 0; x < 128; x++)
            {
                float d = Dist(x, fy);
                if (d > 1f)
                {
                    // laundry painted over the rim: clear saturated, non-teal pixels just outside the drum
                    if (d > 1.15f) continue;
                    var o = px[(127 - fy) * 128 + x];
                    bool teal = o.g > o.r + 0.12f && o.b > o.r + 0.12f;
                    float sat = Mathf.Max(o.r, Mathf.Max(o.g, o.b)) - Mathf.Min(o.r, Mathf.Min(o.g, o.b));
                    if (!teal && sat > 0.25f && o.a > 0.5f) px[(127 - fy) * 128 + x] = deep;
                    continue;
                }
                // darker towards the bottom rim (the drum is deep)
                float down = (fy + 0.5f - dr.cy) / dr.ry;
                px[(127 - fy) * 128 + x] = d > 0.8f && down > 0.2f ? deep : inside;
                // glass: a short curved glint at the top left
                float ang = Mathf.Atan2(-(fy + 0.5f - dr.cy) / dr.ry, (x + 0.5f - dr.cx) / dr.rx) * Mathf.Rad2Deg;
                if (d > 0.62f && d < 0.74f && ang > 105f && ang < 160f) glassPx[(127 - fy) * 128 + x] = white;
            }
        // a small dot under the glint
        float gx = dr.cx - dr.rx * 0.3f, gy = dr.cy - dr.ry * 0.38f;
        for (int fy = 0; fy < 128; fy++)
            for (int x = 0; x < 128; x++)
                if (Mathf.Abs(x + 0.5f - gx) < 1.6f && Mathf.Abs(fy + 0.5f - gy) < 1.6f) glassPx[(127 - fy) * 128 + x] = white;

        Texture2D Tex(Color[] c)
        {
            var t = new Texture2D(128, 128, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(c);
            t.Apply();
            return t;
        }
        var empty = Sprite.Create(Tex(px), new Rect(0, 0, 128, 128), pivot, ppu, 0, SpriteMeshType.FullRect);
        var glass = Sprite.Create(Tex(glassPx), new Rect(0, 0, 128, 128), pivot, ppu, 0, SpriteMeshType.FullRect);
        var center = new Vector2((dr.cx - origin.cx) / ppu, -(dr.cy - origin.cy) / ppu);
        drumCache[key] = (center, Mathf.Min(dr.rx, dr.ry) / ppu, glass);
        return empty;
    }

    /// <summary>The four stain kinds of the team sheets (each fades out over 4 frames).</summary>
    public static readonly string[] StainKeys = { "stain_sauce", "stain_grease", "stain_mud", "stain_grass" };

    /// <summary>Animation frames for a PixelArt key from the team sheets, or null. Ping-pong sheets are expanded (0 1 2 3 2 1).</summary>
    public static Sprite[] TryGetAnim(string key)
    {
        if (!Enabled || !AnimMap.TryGetValue(key, out var e)) return null;
        if (animCache.TryGetValue(key, out var cached)) return cached;
        Sprite[] frames = null;
        var tex = LoadTexture("Overwashed/" + e.file);
        if (tex != null && tex.width >= 512 && tex.height >= 128)
        {
            float ppu = e.opaque / e.width;
            var pivot = new Vector2(e.cx / 128f, 1f - e.cy / 128f);
            if (key == "iron")
            {
                // the board stands still; the iron becomes its own sprite that glides over the cloth
                frames = new[] { BoardWithoutIron(tex, pivot, ppu, (e.cx, e.cy)) };
            }
            else if (key == "rack")
            {
                // the rack stands still; its two clothespins become separate sprites drawn over the clothes
                frames = new[] { RackWithoutPins(tex, pivot, ppu, (e.cx, e.cy)) };
            }
            else if (Drums.ContainsKey(key))
            {
                // washer / dryer: one frame with an empty drum; MachineStation spins the real cloth in it
                frames = new[] { EmptyDrum(key, tex, pivot, ppu, (e.cx, e.cy)) };
            }
            else
            {
                var raw = new Sprite[4];
                for (int i = 0; i < 4; i++)
                    raw[i] = Sprite.Create(tex, new Rect(i * 128, tex.height - 128, 128, 128), pivot, ppu, 0, SpriteMeshType.FullRect);
                frames = e.pingPong ? new[] { raw[0], raw[1], raw[2], raw[3], raw[2], raw[1] } : raw;
            }
        }
        animCache[key] = frames;
        return frames;
    }

    private static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Sprite[,]> characterCache = new Dictionary<string, Sprite[,]>();


    // ---------------- joy's redrawn objects (Art/Overwashed/custom/<key>.png) ----------------

    /// <summary>Use joy's redrawn objects (the Custom set: breaker, bag hooks, desks, doors, floors ...).</summary>
    public static bool UseCustom = true;

    /// <summary>
    /// joy's drawing of a generated object, named after its PixelArt key (most are the generated picture redrawn
    /// at 4x). It takes the generated sprite's place at the same size in the world and the same pivot, so nothing
    /// moves; null when there is none, or when its shape is too far from the generated one to drop in.
    /// </summary>
    // redrawn in another shape on purpose (front_of_house): kept as tall / as wide as the generated one, the other side follows
    private static readonly HashSet<string> CustomFitHeight = new HashSet<string> { "plant" };
    private static readonly HashSet<string> CustomFitWidth = new HashSet<string> { "deco_shelf" };

    public static Sprite TryCustom(string key, Sprite generated)
    {
        if (!Enabled || !UseCustom || generated == null) return null;
        var tex = LoadTexture("Overwashed/custom/" + key);
        if (tex == null) return null;
        var r = generated.rect;
        float genAspect = r.width / r.height, aspect = tex.width / (float)tex.height;
        bool fitHeight = CustomFitHeight.Contains(key), fitWidth = CustomFitWidth.Contains(key);
        if (!fitHeight && !fitWidth && Mathf.Abs(aspect / genAspect - 1f) > 0.2f)
        {
            Debug.LogWarning($"[ART] custom/{key} is {tex.width}x{tex.height}, the generated one {r.width}x{r.height}: kept the generated");
            return null;
        }
        float ppu = fitHeight ? tex.height / (r.height / generated.pixelsPerUnit) : tex.width / (r.width / generated.pixelsPerUnit);
        var pivot = new Vector2(generated.pivot.x / r.width, generated.pivot.y / r.height);
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
    }
    private static Texture2D LoadTexture(string path)
    {
        var tex = Resources.Load<Texture2D>(Root + path);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
        }
        return tex;
    }

    /// <summary>Icon replacing a PixelArt key, or null.</summary>
    public static Sprite TryGetIcon(string key)
    {
        if (!Enabled) return null;
        var cloth = TryGetCloth(key);
        if (cloth != null) return cloth;
        var anim = TryGetAnim(key);
        if (anim != null) return anim[0];
        if (!IconMap.TryGetValue(key, out var entry)) return null;
        if (iconCache.TryGetValue(key, out var cached)) return cached;

        Sprite sprite = null;
        var tex = LoadTexture(entry.path);
        if (tex != null)
        {
            float ppu = tex.width / entry.size;
            sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }
        iconCache[key] = sprite;
        return sprite;
    }

    /// <summary>
    /// Walk/idle frames of a Townsfolk character: [direction, frame].
    /// Direction 0 = down, 1 = left, 2 = right, 3 = up. Frames 0-1 idle, 2-5 walk. Null when missing.
    /// </summary>
    public static Sprite[,] TryGetCharacter(string name, float pixelsPerUnit)
    {
        if (!Enabled || string.IsNullOrEmpty(name)) return null;
        string key = name + "@" + pixelsPerUnit;
        if (characterCache.TryGetValue(key, out var cached)) return cached;

        Sprite[,] frames = null;
        var tex = LoadTexture("Townsfolk/sheets/" + name);
        if (tex != null && tex.width >= 192 && tex.height >= 128)
        {
            frames = new Sprite[4, 6];
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 6; col++)
                {
                    // rows are listed top to bottom, texture coordinates start at the bottom
                    var rect = new Rect(col * 32, (3 - row) * 32, 32, 32);
                    frames[row, col] = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
                }
        }
        characterCache[key] = frames;
        return frames;
    }
}
