using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates placeholder pixel-art sprites in code so the prototype looks like a game without any art assets.
/// Every sprite can be replaced by assigning a real sprite on the ArtLibrary component.
/// </summary>
public static class PixelArt
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    /// <summary>Colours of each cloth (the team sheets have 4 of every garment).</summary>
    public const int ClothColors = 4;

    /// <summary>The art key of a cloth in one of its colours: "cloth_tshirt" (colour 0), "cloth_tshirt_c2" ...</summary>
    public static string ClothKey(ClothType type, int color) => color <= 0 ? ClothKey(type) : ClothKey(type) + "_c" + color;

    public static string ClothKey(ClothType type)
    {
        switch (type)
        {
            case ClothType.Shirt: return "cloth_shirt";
            case ClothType.Sweater: return "cloth_sweater";
            case ClothType.Suit: return "cloth_suit";
            default: return "cloth_tshirt";
        }
    }

    public static Sprite Get(string key)
    {
        if (ArtLibrary.Instance != null)
        {
            var custom = ArtLibrary.Instance.Find(key);
            if (custom != null) return custom;
        }
        var thirdParty = ThirdPartyArt.TryGetIcon(key); // optional downloaded pixel art
        if (thirdParty != null) return thirdParty;
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        s = Build(key);
        var joy = ThirdPartyArt.TryCustom(key, s); // joy's redrawn version of it, same size and pivot
        if (joy != null) s = joy;
        cache[key] = s;
        return s;
    }

    // ---------------- Painter ----------------

    public class Painter
    {
        public readonly int W, H;
        public readonly Color32[] Px;

        public Painter(int w, int h)
        {
            W = w;
            H = h;
            Px = new Color32[w * h];
        }

        public void Set(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            Px[y * W + x] = c;
        }

        public void Rect(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    Set(i, j, c);
        }

        public void Box(int x, int y, int w, int h, Color32 fill, Color32 outline)
        {
            Rect(x, y, w, h, outline);
            Rect(x + 1, y + 1, w - 2, h - 2, fill);
        }

        public void Circle(float cx, float cy, float r, Color32 c)
        {
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float dx = i + 0.5f - cx, dy = j + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r) Set(i, j, c);
                }
        }

        public void HLine(int x0, int x1, int y, Color32 c)
        {
            for (int i = x0; i <= x1; i++) Set(i, y, c);
        }

        public void VLine(int x, int y0, int y1, Color32 c)
        {
            for (int j = y0; j <= y1; j++) Set(x, j, c);
        }
    }

    private static Color32 C(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);

    private static readonly Color32 Outline = C(40, 34, 48);
    private static readonly Color32 Clear = C(0, 0, 0, 0);

    public static Sprite Make(int w, int h, float ppu, Action<Painter> draw) => Make(w, h, ppu, new Vector2(0.5f, 0.5f), draw);

    /// <summary>Same, with the pivot somewhere else (0..1 of the sprite).</summary>
    public static Sprite Make(int w, int h, float ppu, Vector2 pivot, Action<Painter> draw)
    {
        var p = new Painter(w, h);
        draw(p);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(p.Px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    // ---------------- Sprites ----------------

    private static Sprite FoamPatch()
    {
        return Make(48, 24, 16, p =>
        {
            for (int y = 0; y < p.H; y++)
            {
                for (int x = 0; x < p.W; x++)
                {
                    float dx = (x + 0.5f - p.W * 0.5f) / (p.W * 0.5f);
                    float dy = (y + 0.5f - p.H * 0.5f) / (p.H * 0.5f);
                    float distance = dx * dx + dy * dy;
                    if (distance > 1f) continue;
                    if (distance > 0.8f)
                        p.Set(x, y, (x + y) % 5 < 3 ? C(208, 246, 255, 242) : C(77, 178, 217, 200));
                    else
                        p.Set(x, y, C(105, 201, 225, 170));
                }
            }
            p.Circle(12f, 13f, 4.2f, C(211, 244, 249, 190));
            p.Circle(17f, 11f, 3.1f, C(223, 249, 255, 220));
            p.Circle(26f, 16f, 4.5f, C(227, 250, 255, 226));
            p.Circle(30f, 10f, 3.3f, C(220, 249, 255, 205));
            p.Circle(37f, 13f, 2.5f, C(210, 245, 255, 215));
            p.Rect(11, 14, 3, 1, C(255, 255, 255, 220));
            p.Rect(25, 17, 3, 1, C(255, 255, 255, 225));
        });
    }

    private static Sprite EventNano()
    {
        return Make(16, 16, 16, p =>
        {
            p.Box(4, 2, 8, 9, C(78, 191, 165), C(141, 242, 203));
            p.Rect(6, 11, 4, 2, C(154, 237, 216));
            p.Rect(5, 13, 6, 2, C(221, 255, 243));
            p.Rect(6, 5, 4, 4, C(211, 255, 231));
            p.Set(8, 8, C(255, 255, 255));
        });
    }

    private static Sprite EventBasket()
    {
        return Make(16, 16, 16, p =>
        {
            p.Rect(5, 10, 6, 2, C(211, 178, 254));
            p.Rect(4, 9, 2, 3, C(211, 178, 254));
            p.Rect(10, 9, 2, 3, C(211, 178, 254));
            p.Box(2, 4, 12, 6, C(147, 107, 200), C(218, 189, 251));
            p.Rect(3, 5, 10, 1, C(173, 137, 222));
            p.Rect(5, 6, 1, 2, C(221, 198, 255));
            p.Rect(8, 6, 1, 2, C(221, 198, 255));
            p.Rect(11, 6, 1, 2, C(221, 198, 255));
        });
    }

    private static Sprite EventFoam()
    {
        return Make(16, 16, 16, p =>
        {
            p.Circle(6f, 7f, 4.5f, C(125, 220, 248));
            p.Circle(11f, 6f, 3.5f, C(105, 192, 234));
            p.Circle(11f, 12f, 2.4f, C(167, 231, 252));
            p.Rect(4, 8, 2, 1, C(237, 252, 255));
            p.Set(10, 12, C(237, 252, 255));
        });
    }

    private static Sprite EventBlackout()
    {
        return Make(16, 16, 16, p =>
        {
            p.Circle(8f, 9.5f, 5.5f, C(115, 124, 156));
            p.Circle(8f, 9.5f, 4.3f, C(53, 64, 92));
            p.Rect(6, 3, 4, 3, C(115, 124, 156));
            p.Rect(6, 3, 4, 1, C(232, 174, 104));
            p.Rect(7, 2, 2, 1, C(232, 174, 104));
            for (int x = 2; x < 14; x++)
                p.Rect(x, 14 - x / 2, 1, 2, C(255, 218, 146));
        });
    }

    // the other events' icons, in the same 16x16 style (menu chips, tutorial, the event card in the corner)

    private static Sprite EventKid()
    {
        return Make(16, 16, 16, p =>
        {
            p.Circle(8f, 8f, 5.5f, C(238, 190, 150));                 // face
            p.Rect(3, 11, 10, 3, C(226, 92, 82));                     // cap
            p.Rect(10, 11, 5, 1, C(190, 62, 58));                     // peak
            p.Rect(5, 7, 2, 2, C(52, 46, 60));                        // eyes
            p.Rect(9, 7, 2, 2, C(52, 46, 60));
            p.Rect(6, 4, 4, 1, C(150, 70, 66));                       // grin
            p.Circle(3.5f, 3.5f, 2.2f, C(132, 98, 64));               // mud splat
            p.Set(1, 6, C(132, 98, 64));
        });
    }

    private static Sprite EventKit()
    {
        return Make(16, 16, 16, p =>
        {
            p.Rect(6, 11, 4, 2, C(120, 128, 140));                    // handle
            p.Box(2, 3, 12, 8, C(214, 92, 70), C(255, 160, 120));    // toolbox
            p.Rect(2, 7, 12, 1, C(160, 60, 48));
            p.Rect(8, 4, 2, 2, C(255, 224, 110));                     // bolt
            p.Rect(7, 6, 2, 2, C(255, 224, 110));
            p.Rect(6, 8, 2, 2, C(255, 224, 110));
        });
    }

    private static Sprite EventVip()
    {
        return Make(16, 16, 16, p =>
        {
            p.Rect(2, 4, 12, 5, C(240, 190, 70));                     // crown
            p.Rect(2, 9, 2, 4, C(240, 190, 70));
            p.Rect(7, 9, 2, 5, C(240, 190, 70));
            p.Rect(12, 9, 2, 4, C(240, 190, 70));
            p.Rect(2, 4, 12, 1, C(190, 130, 40));
            p.Rect(4, 6, 2, 2, C(230, 80, 110));                      // gems
            p.Rect(7, 6, 2, 2, C(110, 200, 240));
            p.Rect(10, 6, 2, 2, C(230, 80, 110));
            p.Set(3, 12, C(255, 240, 170));
            p.Set(8, 13, C(255, 240, 170));
        });
    }

    private static Sprite EventFocus()
    {
        return Make(16, 16, 16, p =>
        {
            p.Rect(3, 14, 10, 1, C(150, 120, 90));                    // hourglass frame
            p.Rect(3, 1, 10, 1, C(150, 120, 90));
            for (int y = 2; y < 14; y++)
            {
                int half = Mathf.Abs(y - 7) / 2 + 1;
                p.Rect(8 - half - 1, y, 1, 1, C(180, 200, 230));
                p.Rect(8 + half, y, 1, 1, C(180, 200, 230));
            }
            p.Rect(6, 11, 4, 2, C(226, 230, 240));                    // sand, stopped
            p.Rect(7, 3, 2, 2, C(226, 230, 240));
            p.Rect(7, 7, 2, 2, C(150, 170, 210));
        });
    }

    private static Sprite EventOverclock()
    {
        return Make(16, 16, 16, p =>
        {
            Color32 o = C(255, 150, 40), y = C(255, 226, 110);
            p.Rect(8, 12, 4, 3, o);                                   // zig-zag bolt
            p.Rect(6, 9, 4, 3, o);
            p.Rect(4, 7, 9, 2, o);
            p.Rect(7, 4, 4, 3, o);
            p.Rect(5, 1, 3, 3, o);
            p.Rect(9, 13, 2, 1, y);
            p.Rect(7, 10, 2, 1, y);
            p.Rect(5, 7, 6, 1, y);
            p.Rect(8, 5, 2, 1, y);
        });
    }

    private static Sprite EventLavender()
    {
        return Make(16, 16, 16, p =>
        {
            p.Rect(7, 1, 2, 7, C(110, 170, 100));                     // stem
            p.Rect(4, 4, 3, 1, C(110, 170, 100));
            for (int i = 0; i < 4; i++)                                // flower buds
            {
                p.Circle(6.5f, 8f + i * 1.8f, 1.6f, C(170, 120, 230));
                p.Circle(9.5f, 8.8f + i * 1.8f, 1.6f, C(196, 150, 245));
            }
            p.Set(8, 15, C(220, 190, 255));
            p.Set(13, 12, C(220, 190, 255));                           // drifting petals
            p.Set(2, 10, C(220, 190, 255));
        });
    }

    private static Sprite EventSteam()
    {
        return Make(16, 16, 16, p =>
        {
            p.Circle(5f, 7f, 3.6f, C(214, 226, 236));
            p.Circle(10f, 8f, 4.3f, C(232, 240, 247));
            p.Circle(8f, 11.5f, 3.2f, C(244, 248, 252));
            p.Rect(3, 4, 11, 2, C(200, 214, 226));
            p.Rect(7, 7, 2, 3, C(120, 140, 170));                     // "?"
            p.Rect(8, 10, 2, 1, C(120, 140, 170));
            p.Rect(7, 5, 2, 1, C(120, 140, 170));
        });
    }

    private static Sprite EventStatic()
    {
        return Make(16, 16, 16, p =>
        {
            p.Box(2, 2, 10, 9, C(96, 150, 220), C(160, 205, 255));   // sweater
            p.Rect(0, 7, 2, 4, C(96, 150, 220));                      // sleeves
            p.Rect(12, 7, 2, 4, C(96, 150, 220));
            p.Rect(5, 10, 4, 1, C(60, 100, 170));                     // collar
            p.Rect(13, 13, 2, 2, C(255, 240, 130));                   // sparks
            p.Rect(14, 11, 1, 1, C(255, 240, 130));
            p.Rect(11, 14, 1, 1, C(255, 240, 130));
            p.Rect(1, 13, 1, 2, C(255, 240, 130));
        });
    }

    private static Sprite OrderCard()
    {
        return Make(16, 16, 16, p =>
        {
            p.Box(1, 3, 14, 10, C(233, 241, 247), C(88, 126, 160));
            p.Rect(3, 8, 4, 3, C(106, 163, 204));
            p.HLine(9, 12, 10, C(86, 110, 137));
            p.HLine(9, 12, 8, C(142, 161, 178));
            p.HLine(3, 12, 5, C(104, 178, 156));
        });
    }


    private static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

    /// <summary>The sprite of a key cut down to its drawn part (no empty margin), pivot in the middle: for small
    /// pictures in the UI, so a sprite with room around it (the drying rack) sits centred like the others.</summary>
    public static Sprite Icon(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (iconCache.TryGetValue(key, out var hit) && hit != null) return hit;
        var s = Get(key);
        if (s == null) return null;
        Sprite result = s;
        try
        {
            var tex = CharacterAnimator.Readable(s.texture);
            var r = s.textureRect;
            int x0 = (int)r.x, y0 = (int)r.y, w = (int)r.width, h = (int)r.height;
            var px = tex.GetPixels(x0, y0, w, h);
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 0.1f) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            if (maxX >= 0 && (minX > 0 || minY > 0 || maxX < w - 1 || maxY < h - 1))
            {
                int cw = maxX - minX + 1, ch = maxY - minY + 1;
                var t = new Texture2D(cw, ch, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels(tex.GetPixels(x0 + minX, y0 + minY, cw, ch));
                t.Apply();
                result = Sprite.Create(t, new Rect(0, 0, cw, ch), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
        }
        catch (System.Exception) { result = s; }
        iconCache[key] = result;
        return result;
    }
    /// <summary>The generated picture, whatever replaces it (tools: comparing the sizes).</summary>
    public static Sprite Generated(string key) => Build(key);

    private static Sprite Build(string key)
    {
        if (key.StartsWith("cloth_")) { var cloth = BuildClothVariant(key); if (cloth != null) return cloth; }
        if (key.StartsWith("swing_door_front_")) return SwingDoor(int.Parse(key.Substring("swing_door_front_".Length)), true);
        if (key.StartsWith("swing_door_")) return SwingDoor(int.Parse(key.Substring("swing_door_".Length)), false);
        if (key.StartsWith("entrance_door_")) return EntranceDoor(int.Parse(key.Substring("entrance_door_".Length)));
        switch (key)
        {
            case "corridor": return Corridor();
            case "doormat": return DoorMat();
            case "white": return Make(4, 4, 4, p => p.Rect(0, 0, 4, 4, C(255, 255, 255)));
            case "player": return Player(C(60, 140, 200), C(90, 60, 40));
            case "kid": return Kid();
            case "washer": return Machine(C(232, 234, 240), C(150, 160, 175), C(90, 150, 215), C(170, 210, 245));
            case "dryer": return Machine(C(245, 225, 200), C(220, 140, 70), C(70, 70, 85), C(140, 140, 160));
            case "drycleaner": return DryCleaner();
            case "handwash": return HandWash();
            case "rack": return Rack();
            case "brush": return Brush();
            // Fix Bench tools (each lies on the bench until it is used) and the defect marks on the clothes
            case "spray_bottle": return SprayBottle();
            case "sponge": return Sponge();
            case "steamer": return Steamer();
            case "dye_bottle": return DyeBottle();
            case "tool_shadow": return ToolShadow();
            case "mark_mold": return MarkMold();
            case "mark_scorch": return MarkScorch();
            case "mark_singe": return MarkSinge();
            case "mark_wrinkle": return MarkWrinkle();
            // sewing needle (silver, eye at the top, a red thread tail) and one stitch of thread
            case "needle": return Make(4, 9, 16, p => { p.VLine(1, 0, 7, C(210, 215, 225)); p.Set(1, 0, C(150, 155, 165)); p.Set(1, 7, Outline); p.Set(1, 8, C(210, 215, 225)); p.Set(2, 8, C(220, 70, 70)); p.Set(3, 7, C(220, 70, 70)); });
            case "stitch": return Make(3, 2, 16, p => { p.Rect(0, 0, 3, 1, C(60, 40, 60)); p.Rect(0, 1, 3, 1, C(250, 240, 210)); });
            case "foam_patch": return FoamPatch();
            case "event_nano": return EventNano();
            case "event_basket": return EventBasket();
            case "event_foam": return EventFoam();
            case "event_blackout": return EventBlackout();
            case "event_kid": return EventKid();
            case "event_kit": return EventKit();
            case "event_vip": return EventVip();
            case "event_focus": return EventFocus();
            case "event_overclock": return EventOverclock();
            case "event_lavender": return EventLavender();
            case "event_steam": return EventSteam();
            case "event_static": return EventStatic();
            case "order_card": return OrderCard();
            case "foam_s": return Make(3, 3, 16, p => { p.Rect(0, 1, 3, 1, C(235, 245, 255)); p.Rect(1, 0, 1, 3, C(235, 245, 255)); p.Set(1, 1, C(255, 255, 255)); });
            case "foam_l": return Make(5, 5, 16, p => { p.Circle(2f, 2f, 2.3f, C(200, 228, 248)); p.Circle(2f, 2f, 1.5f, C(250, 252, 255)); p.Set(1, 3, C(255, 255, 255)); });
            case "iron": return IronBoard();
            case "fold": return FoldTable();
            case "counter": return Counter();
            case "table": return Table();
            // plastic bags: green = done, yellow = handed back unfinished, red = ruined
            case "bag_done": return Bag(C(200, 240, 200, 115), C(70, 150, 85, 240), C(50, 130, 70));
            case "return_bag":
            case "bag_unfinished": return Bag(C(250, 236, 170, 120), C(200, 160, 40, 240), C(215, 160, 20));
            case "bag_ruined": return Bag(C(250, 200, 200, 120), C(190, 70, 70, 240), C(190, 40, 40));
            case "kit": return Kit();
            case "bolt": return Bolt();
            case "cloth_tshirt": return TShirt(C(220, 70, 70), false);
            case "cloth_tshirt_folded": return Folded(C(220, 70, 70), C(180, 50, 50));
            case "cloth_shirt": return Shirt(false);
            case "cloth_shirt_folded": return Folded(C(170, 205, 240), C(130, 170, 210));
            case "cloth_sweater": return Sweater();
            case "cloth_sweater_folded": return Folded(C(80, 160, 90), C(55, 120, 65));
            case "cloth_suit": return Suit();
            case "cloth_suit_folded": return Folded(C(50, 60, 95), C(35, 40, 70));
            case "stain": return Stain();
            case "broken": return Broken();
            case "wall": return WorkshopWall(20);
            case "wall_front": return FrontWall(20);
            // things on the walls
            case "deco_clock": return WallClock();
            case "clock_hand_h": return ClockHand(3, C(200, 60, 50));
            case "clock_hand_m": return ClockHand(4, Outline);
            case "deco_prices": return PriceBoard();
            case "deco_poster": return Poster();
            case "deco_shelf": return WallShelf();
            case "deco_notice": return NoticeBoard();
            case "deco_window": return WallWindow();
            case "deco_lamp": return WallLamp();
            case "floor": return Floor(20, 9);
            case "floor_front": return FloorFront(20, 9);
            case "shadow": return Shadow();
            case "shadow_dropoff": return Make(128, 32, 64, p =>
            {
                // A 32-pixel shadow loses a whole 1/32 of the long counter at each end.
                p.Rect(0, 4, 128, 28, C(20, 15, 30, 60));
                p.Rect(1, 0, 126, 4, C(20, 15, 30, 60));
                p.Rect(1, 4, 126, 28, C(20, 15, 30, 110));
            });
            case "shadow_box": return Make(32, 8, 16, p =>
            {
                // contact shadow of a box (counter, table): a flat band with soft ends and a softer bottom edge
                for (int j = 0; j < 8; j++)
                    for (int i = 0; i < 32; i++)
                    {
                        bool edge = i == 0 || i == 31 || j == 0;
                        bool corner = (i == 0 || i == 31) && (j == 0 || j == 7);
                        if (corner) continue;
                        p.Set(i, j, C(20, 15, 30, edge ? 60 : 110));
                    }
            });
            case "star": return Star();
            case "defect": return DefectIcon();
            case "fixbench": return FixBench();
            case "counter_h": return CounterH();
            case "counter_pickup": return CounterPickup();
            case "hand": return Make(4, 4, 24, p => { p.Rect(1, 0, 2, 4, Outline); p.Rect(0, 1, 4, 2, Outline); p.Rect(1, 1, 2, 2, C(255, 255, 255)); });
            case "select_frame": return Make(22, 22, 16, p =>
            {
                // four white corner brackets with a dark outline (tinted yellow / green in code)
                var w = C(255, 255, 255);
                void Corner(int x, int y, int dx, int dy)
                {
                    for (int i = -1; i < 7; i++) { p.Set(x + dx * i, y - dy, Outline); p.Set(x + dx * i, y + dy * 2, Outline); }
                    for (int i = -1; i < 7; i++) { p.Set(x - dx, y + dy * i, Outline); p.Set(x + dx * 2, y + dy * i, Outline); }
                    p.Set(x + dx * 6, y, Outline); p.Set(x + dx * 6, y + dy, Outline); p.Set(x, y + dy * 6, Outline); p.Set(x + dx, y + dy * 6, Outline);
                    for (int i = 0; i < 6; i++) { p.Set(x + dx * i, y, w); p.Set(x + dx * i, y + dy, w); p.Set(x, y + dy * i, w); p.Set(x + dx, y + dy * i, w); }
                }
                Corner(1, 1, 1, 1);
                Corner(20, 1, -1, 1);
                Corner(1, 20, 1, -1);
                Corner(20, 20, -1, -1);
            });
            case "stanchion": return Make(8, 15, 16, p =>
            {
                // brass queue post: round base, thin pole, ball cap (the rope hangs from just under the cap)
                Color32 brass = C(220, 172, 62), dark = C(158, 112, 36), lit = C(252, 228, 140);
                p.Box(0, 0, 8, 3, dark, Outline);
                p.HLine(1, 6, 1, brass);
                p.HLine(2, 5, 2, lit);
                p.Rect(2, 3, 4, 9, Outline);
                p.Rect(3, 3, 2, 9, brass);
                p.VLine(3, 3, 11, lit);
                p.Box(1, 11, 6, 4, brass, Outline);
                p.Rect(2, 12, 4, 1, dark);
                p.Set(2, 13, lit);
            });
            case "rope": return Make(16, 6, 16, p =>
            {
                // red velvet rope sagging between two posts (stretched sideways to the gap)
                for (int x = 0; x < 16; x++)
                {
                    int y = Mathf.RoundToInt(4f - 3f * Mathf.Sin(Mathf.PI * x / 15f));
                    p.Set(x, y - 1, C(96, 14, 26));
                    p.Set(x, y, C(192, 34, 48));
                    if (y + 1 < 6) p.Set(x, y + 1, C(236, 96, 100));
                }
            });
            case "door": return DoorSprite();

            case "plant": return Plant();
            case "coffee": return Coffee();
            case "fire_0": return Flame(0);
            case "fire_1": return Flame(1);
            case "fire_2": return Flame(2);
            case "extinguisher": return Extinguisher();
            case "tag_chip": return TagChip();
            case "pip": return Make(4, 4, 16, p => { p.Box(0, 0, 4, 4, C(255, 255, 255), Outline); p.Set(1, 2, C(255, 255, 255)); });
            case "star_big": return BigStar();
            case "bag_supply": return BagSupplyArt(true);
            case "bag_supply_empty": return BagSupplyArt(false);
            case "bag_rack": return BagRack();
            case "ext_stand": return ExtinguisherStand();
            case "breaker": return BreakerBox();
            case "foam_blob": return FoamBlob(false);
            case "floor_drain": return FloorDrain();
            case "guide_arrow": return GuideArrow();
            case "steam_puff": return SteamPuff(false);
            case "steam_puff_b": return SteamPuff(true);
            case "steam_cloud": return SteamCloud();
            case "foam_blob_b": return FoamBlob(true);
            case "breaker_lever": return Make(5, 3, 16, p => { p.Box(0, 0, 5, 3, C(230, 230, 236), Outline); p.HLine(1, 3, 1, C(255, 255, 255)); });
            case "smoke": return Make(6, 6, 16, p => p.Circle(3, 3, 2.8f, C(120, 120, 130, 200)));
            case "suds_s": return Make(5, 5, 72, p => { p.Circle(2f, 2f, 2.2f, C(170, 215, 245)); p.Circle(2f, 2f, 1.4f, C(250, 252, 255)); p.Set(1, 3, C(255, 255, 255)); });
            case "suds_l": return Make(8, 8, 72, p => { p.Circle(3.5f, 3.5f, 3.6f, C(170, 215, 245)); p.Circle(3.5f, 3.5f, 2.7f, C(245, 250, 255)); p.Rect(2, 5, 2, 1, C(255, 255, 255)); });
            case "spark": return Make(3, 3, 16, p => p.Rect(0, 0, 3, 3, C(255, 255, 255)));
            case "customer": return Player(C(200, 120, 160), C(60, 40, 30));
            case "assistant": return Player(C(240, 170, 60), C(40, 30, 30));
            case "vip": return Make(12, 8, 16, p => { p.Rect(0, 0, 12, 4, C(255, 210, 60)); p.Rect(0, 4, 2, 4, C(255, 210, 60)); p.Rect(5, 4, 2, 4, C(255, 210, 60)); p.Rect(10, 4, 2, 4, C(255, 210, 60)); });
            case "mood_ok": return Mood(C(120, 220, 120), false);
            case "mood_angry": return Mood(C(240, 90, 80), true);
            case "ui_panel": return UiRound(false);
            case "ui_select_frame":
            {
                // the world's select_frame corners, 9-sliced so the corners keep their size on a card
                var src = Get("select_frame");
                return Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), 16, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
            }
            case "ui_button": return UiRound(true);
        }
        Debug.LogWarning("PixelArt: unknown key " + key);
        return Make(8, 8, 8, p => p.Rect(0, 0, 8, 8, C(255, 0, 255)));
    }

    private static Sprite Player(Color32 shirt, Color32 hair)
    {
        return Make(16, 20, 16, p =>
        {
            var skin = C(250, 210, 170);
            // legs
            p.Rect(5, 0, 2, 4, C(50, 50, 70));
            p.Rect(9, 0, 2, 4, C(50, 50, 70));
            // body
            p.Box(3, 3, 10, 8, shirt, Outline);
            // apron
            p.Rect(5, 4, 6, 6, C(245, 245, 245));
            p.Rect(6, 7, 4, 1, C(200, 200, 210));
            // arms
            p.Rect(2, 5, 1, 4, skin);
            p.Rect(13, 5, 1, 4, skin);
            // head
            p.Circle(8, 14.5f, 4.6f, Outline);
            p.Circle(8, 14.5f, 3.8f, skin);
            // hair
            p.Rect(4, 16, 8, 3, hair);
            p.Rect(4, 15, 2, 1, hair);
            // eyes
            p.Set(6, 14, Outline);
            p.Set(9, 14, Outline);
            p.Set(7, 12, C(220, 120, 110));
            p.Set(8, 12, C(220, 120, 110));
        });
    }

    private static Sprite Kid()
    {
        return Make(14, 16, 16, p =>
        {
            var skin = C(250, 215, 180);
            p.Rect(4, 0, 2, 3, C(60, 60, 90));
            p.Rect(8, 0, 2, 3, C(60, 60, 90));
            p.Box(3, 2, 8, 6, C(250, 200, 60), Outline);
            p.Rect(4, 4, 6, 1, C(230, 120, 40));
            p.Circle(7, 10.5f, 4f, Outline);
            p.Circle(7, 10.5f, 3.2f, skin);
            // cap
            p.Rect(3, 12, 8, 3, C(220, 50, 50));
            p.Rect(9, 12, 4, 1, C(180, 30, 30));
            p.Set(5, 10, Outline);
            p.Set(8, 10, Outline);
            p.Rect(6, 8, 2, 1, C(200, 80, 80));
        });
    }

    private static Sprite Machine(Color32 body, Color32 panel, Color32 glass, Color32 glassHi)
    {
        return Make(24, 24, 16, p =>
        {
            p.Box(0, 0, 24, 24, body, Outline);
            // depth: darker base + right side, lit top edge
            p.Rect(1, 1, 22, 3, C(body.r * 7 / 10, body.g * 7 / 10, body.b * 7 / 10));
            p.Rect(20, 4, 3, 14, C(body.r * 85 / 100, body.g * 85 / 100, body.b * 85 / 100));
            // control panel
            p.Rect(1, 18, 22, 5, panel);
            p.HLine(1, 22, 18, Outline);
            p.Circle(4.5f, 20.5f, 1.6f, C(60, 60, 70));
            p.Circle(8.5f, 20.5f, 1.6f, C(60, 60, 70));
            p.Rect(14, 19, 7, 3, C(30, 40, 30));
            p.Rect(15, 20, 3, 1, C(90, 230, 120));
            // door
            p.Circle(12, 9.5f, 7.6f, Outline);
            p.Circle(12, 9.5f, 6.8f, C(170, 175, 185));
            p.Circle(12, 9.5f, 5.4f, glass);
            p.Circle(10, 11.5f, 1.8f, glassHi);
            p.Rect(19, 8, 2, 3, C(120, 120, 130));
        });
    }

    private static Sprite DryCleaner()
    {
        return Make(24, 24, 16, p =>
        {
            p.Box(0, 0, 24, 24, C(110, 180, 175), Outline);
            p.Rect(1, 1, 22, 2, C(80, 140, 135));
            p.Rect(1, 18, 22, 5, C(40, 90, 95));
            p.HLine(1, 22, 18, Outline);
            p.Rect(3, 20, 4, 1, C(240, 220, 90));
            p.Rect(9, 20, 4, 1, C(240, 220, 90));
            p.Rect(15, 19, 6, 3, C(20, 30, 30));
            p.Rect(16, 20, 2, 1, C(250, 120, 90));
            // square window with a hanger inside
            p.Box(4, 3, 16, 13, C(200, 230, 235), Outline);
            p.Rect(5, 4, 14, 11, C(150, 200, 210));
            p.Set(12, 13, Outline);
            p.Set(12, 12, Outline);
            p.HLine(8, 16, 10, Outline);
            p.Set(9, 11, Outline);
            p.Set(15, 11, Outline);
            p.Rect(6, 13, 3, 1, C(230, 245, 250));
        });
    }

    private static Sprite HandWash()
    {
        return Make(20, 22, 16, p =>
        {
            // legs + thick front face + lit top edge give the table depth
            p.Rect(1, 0, 3, 5, Outline);
            p.Rect(16, 0, 3, 5, Outline);
            p.Rect(2, 1, 1, 3, C(95, 65, 45));
            p.Rect(17, 1, 1, 3, C(95, 65, 45));
            p.Box(0, 4, 20, 18, C(185, 140, 95), Outline);
            p.Rect(1, 5, 18, 4, C(135, 95, 62));          // front face
            p.HLine(1, 18, 5, C(110, 76, 50));            // bottom of the face is darker
            p.HLine(1, 18, 9, Outline);
            for (int y = 13; y < 21; y += 3) p.HLine(1, 18, y, C(168, 124, 84));
            p.VLine(18, 10, 20, C(160, 118, 80));          // right side in shade
            p.HLine(1, 18, 20, C(225, 188, 140));         // back edge catches the light
        });
    }

    private static Sprite Rack()
    {
        return Make(44, 22, 16, p =>
        {
            // shadow
            p.Rect(2, 0, 40, 2, C(0, 0, 0, 40));
            // posts
            p.Box(1, 1, 4, 20, C(160, 110, 70), Outline);
            p.Box(39, 1, 4, 20, C(160, 110, 70), Outline);
            // lines
            p.HLine(4, 40, 17, C(220, 220, 230));
            p.HLine(4, 40, 16, C(150, 150, 160));
            p.HLine(4, 40, 9, C(220, 220, 230));
            p.HLine(4, 40, 8, C(150, 150, 160));
            // pegs
            for (int x = 9; x < 40; x += 6)
            {
                p.Rect(x, 16, 1, 3, C(240, 180, 60));
            }
        });
    }

    /// <summary>Scrub brush lying on its side: the wooden back's top face, its darker front side, the bristles
    /// below it (pivot at the bristles).</summary>
    private static Sprite Brush()
    {
        var p = new Painter(10, 7);
        p.Box(0, 2, 10, 5, C(190, 130, 70), Outline);
        p.HLine(1, 8, 5, C(225, 170, 105));   // top face, lit
        p.HLine(1, 8, 4, C(205, 148, 85));    // top face
        p.HLine(1, 8, 3, C(150, 98, 50));     // front side (shade)
        for (int x = 1; x < 9; x += 2) { p.Rect(x, 0, 1, 2, C(240, 220, 160)); }
        for (int x = 2; x < 9; x += 2) p.Set(x, 1, C(200, 180, 125)); // bristles behind, in the shade
        var tex = new Texture2D(10, 7, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(p.Px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 10, 7), new Vector2(0.5f, 0.15f), 16, 0, SpriteMeshType.FullRect);
    }

    private static Sprite IronBoard()
    {
        return Make(30, 20, 16, p =>
        {
            // legs (shadow)
            p.Rect(6, 0, 2, 4, C(90, 90, 100));
            p.Rect(20, 0, 2, 4, C(90, 90, 100));
            // board (pointy on the right)
            p.Rect(1, 4, 22, 12, Outline);
            for (int i = 0; i < 6; i++) p.Rect(23 + i, 5 + i, 1, 10 - i * 2, Outline);
            p.Rect(2, 5, 21, 10, C(170, 190, 225));
            for (int i = 0; i < 5; i++) p.Rect(23 + i, 6 + i, 1, 8 - i * 2, C(170, 190, 225));
            for (int x = 3; x < 22; x += 4) p.Rect(x, 7, 2, 1, C(140, 160, 205));
            for (int x = 5; x < 22; x += 4) p.Rect(x, 12, 2, 1, C(140, 160, 205));
            // iron
            p.Box(18, 14, 9, 5, C(230, 80, 70), Outline);
            p.Rect(20, 18, 5, 2, Outline);
        });
    }

    private static Sprite FoldTable()
    {
        // 1.5 x 1.5 units: a wooden table with a light folding mat in the middle (the cloth is folded there),
        // a small stack of finished packages at the back left and an open box at the front right
        return Make(24, 24, 16, p =>
        {
            p.Box(0, 0, 24, 24, C(200, 160, 110), Outline);
            p.Rect(1, 1, 22, 3, C(160, 120, 80));            // front face
            p.HLine(1, 22, 4, Outline);
            for (int y = 8; y < 23; y += 5) p.HLine(1, 22, y, C(185, 145, 100));
            // folding mat
            p.Box(5, 7, 14, 11, C(236, 226, 200), C(150, 125, 95));
            for (int x = 8; x < 18; x += 3) p.Set(x, 8, C(190, 175, 150)); // measuring marks
            for (int y = 10; y < 17; y += 3) p.Set(6, y, C(190, 175, 150));
            // finished packages (back left corner): two folded clothes with a ribbon
            p.Box(1, 15, 5, 4, C(220, 70, 70), Outline);
            p.HLine(2, 4, 16, C(180, 50, 50));
            p.Box(1, 18, 5, 4, C(170, 205, 240), Outline);
            p.HLine(2, 4, 19, C(130, 170, 210));
            p.VLine(3, 16, 20, C(250, 230, 120));
            // open box (front right corner)
            p.Box(19, 4, 5, 5, C(210, 170, 110), Outline);
            p.HLine(20, 22, 7, C(170, 130, 80));
            p.Set(19, 9, C(210, 170, 110)); p.Set(23, 9, C(210, 170, 110));  // open flaps
        });
    }

    private static Sprite Counter()
    {
        return Make(22, 70, 16, p =>
        {
            p.Box(0, 0, 22, 70, C(150, 95, 60), Outline);
            p.Rect(1, 1, 3, 68, C(115, 70, 45));
            p.Rect(18, 1, 3, 68, C(180, 120, 80));
            for (int y = 17; y < 69; y += 17) p.HLine(1, 20, y, C(120, 75, 50));
            // bell on top
            p.Circle(11, 66, 2.5f, C(240, 200, 60));
            p.Rect(8, 63, 7, 1, Outline);
        });
    }

    private static Sprite Table()
    {
        return Make(28, 28, 20, p => // 1.4 x 1.4 units: the top (17 px) leaves a margin around a cloth
        {
            // legs + thick front face + lit top edge give the table depth
            p.Rect(1, 0, 3, 5, Outline);
            p.Rect(24, 0, 3, 5, Outline);
            p.Rect(2, 1, 1, 3, C(95, 65, 45));
            p.Rect(25, 1, 1, 3, C(95, 65, 45));
            p.Box(0, 4, 28, 24, C(185, 140, 95), Outline);
            p.Rect(1, 5, 26, 4, C(135, 95, 62));          // front face
            p.HLine(1, 26, 5, C(110, 76, 50));            // bottom of the face is darker
            p.HLine(1, 26, 9, Outline);
            for (int y = 13; y < 26; y += 3) p.HLine(1, 26, y, C(168, 124, 84));
            p.VLine(26, 10, 26, C(160, 118, 80));          // right side in shade
            p.HLine(1, 26, 26, C(225, 188, 140));         // back edge catches the light
        });
    }

    /// <summary>Clear plastic bag sealed with red tape, drawn over a cloth handed back as it is (ruined or
    /// unfinished). 20 px around the 16 px cloth (centred: x 2..17, y 3..18), so the whole cloth is inside,
    /// sleeves included, and two bags side by side on the counter don't touch.</summary>
    /// <summary>A see-through plastic bag around a cloth, tied at the neck; film / edge / tie colours say what it is.</summary>
    private static Sprite Bag(Color32 film, Color32 edge, Color32 red)
    {
        return Make(20, 22, 16, p =>
        {
            var shine = C(255, 255, 255, 160);
            p.Rect(1, 1, 18, 18, film);
            p.HLine(2, 17, 0, edge);
            p.VLine(0, 1, 17, edge);
            p.VLine(19, 1, 17, edge);
            p.Set(1, 1, edge); p.Set(18, 1, edge);
            // shoulders gathering into the neck
            p.HLine(1, 6, 18, edge); p.HLine(13, 18, 18, edge);
            p.Rect(7, 18, 6, 2, film);
            p.VLine(6, 18, 19, edge); p.VLine(13, 18, 19, edge);
            // red tie at the neck, two loose ends
            p.HLine(6, 13, 20, red);
            p.Set(7, 21, red); p.Set(12, 21, red);
            // shine on the plastic
            p.VLine(2, 4, 14, shine);
            p.Set(3, 15, shine); p.Set(3, 16, shine);
        });
    }

    private static Sprite Kit()
    {
        return Make(16, 14, 16, p =>
        {
            p.Box(1, 0, 14, 10, C(245, 200, 40), Outline);
            p.Rect(5, 10, 6, 3, Outline);
            p.Rect(6, 11, 4, 1, C(245, 200, 40));
            // lightning
            p.Rect(8, 6, 2, 3, Outline);
            p.Rect(6, 4, 4, 2, Outline);
            p.Rect(6, 1, 2, 3, Outline);
        });
    }

    private static Sprite Bolt()
    {
        return Make(8, 10, 16, p =>
        {
            p.Rect(4, 6, 3, 4, C(255, 220, 40));
            p.Rect(2, 4, 5, 2, C(255, 220, 40));
            p.Rect(1, 0, 3, 4, C(255, 220, 40));
        });
    }

    private static Sprite TShirt(Color32 col, bool unused)
    {
        return Make(16, 16, 16, p =>
        {
            var dark = C(col.r * 3 / 4, col.g * 3 / 4, col.b * 3 / 4);
            // sleeves
            p.Box(0, 9, 5, 5, col, Outline);
            p.Box(11, 9, 5, 5, col, Outline);
            // body
            p.Box(3, 1, 10, 14, col, Outline);
            p.Rect(4, 2, 8, 1, dark);
            // neck
            p.Rect(6, 13, 4, 2, Outline);
            p.Rect(7, 14, 2, 1, Clear);
            // print
            p.Circle(8, 8, 2.2f, C(250, 240, 200));
        });
    }

    private static Sprite Shirt(bool unused)
    {
        var col = C(170, 205, 240);
        return Make(16, 16, 16, p =>
        {
            p.Box(0, 4, 4, 10, col, Outline);
            p.Box(12, 4, 4, 10, col, Outline);
            p.Box(3, 1, 10, 14, col, Outline);
            // collar
            p.Rect(5, 13, 2, 2, C(250, 250, 250));
            p.Rect(9, 13, 2, 2, C(250, 250, 250));
            p.VLine(8, 2, 12, C(120, 150, 190));
            for (int y = 3; y < 12; y += 3) p.Set(7, y, C(255, 255, 255));
            p.Rect(10, 9, 2, 2, C(140, 175, 215));
        });
    }

    private static Sprite Sweater()
    {
        var col = C(80, 160, 90);
        var dark = C(55, 120, 65);
        return Make(16, 16, 16, p =>
        {
            p.Box(0, 2, 4, 12, col, Outline);
            p.Box(12, 2, 4, 12, col, Outline);
            p.Box(3, 1, 10, 14, col, Outline);
            // knit pattern
            for (int y = 4; y < 13; y += 3)
                for (int x = 4; x < 12; x += 2)
                    p.Set(x + (y / 3) % 2, y, dark);
            // ribbed hem & cuffs
            p.Rect(4, 2, 8, 1, dark);
            p.Rect(1, 3, 2, 1, dark);
            p.Rect(13, 3, 2, 1, dark);
            p.Rect(6, 13, 4, 2, dark);
        });
    }

    private static Sprite Suit()
    {
        var col = C(50, 60, 95);
        return Make(16, 16, 16, p =>
        {
            p.Box(0, 3, 4, 11, col, Outline);
            p.Box(12, 3, 4, 11, col, Outline);
            p.Box(3, 1, 10, 14, col, Outline);
            // white shirt V
            for (int i = 0; i < 5; i++) p.Rect(6 + i / 2, 14 - i * 2, 4 - (i / 2) * 2, 2, C(245, 245, 245));
            // tie
            p.Rect(7, 8, 2, 6, C(200, 50, 60));
            // buttons
            p.Set(7, 5, C(200, 190, 120));
            p.Set(7, 3, C(200, 190, 120));
            p.Rect(4, 10, 2, 1, C(80, 90, 130));
        });
    }


    /// <summary>
    /// Colour variants of the clothes. A folded one ("..._folded") is the generated stack in the main colour of the
    /// team sheet when there is one; a colour key with no team art ("cloth_tshirt_c2") falls back to the default
    /// colour. Null: not a variant, build it the normal way.
    /// </summary>
    private static Sprite BuildClothVariant(string key)
    {
        bool folded = key.EndsWith("_folded");
        string flat = folded ? key.Substring(0, key.Length - "_folded".Length) : key;
        if (folded)
        {
            var sheet = ThirdPartyArt.TryGetIcon(flat);
            if (sheet != null)
            {
                Color32 col = ThirdPartyArt.MainColor(sheet);
                var dark = new Color32((byte)(col.r * 0.75f), (byte)(col.g * 0.75f), (byte)(col.b * 0.75f), 255);
                return Folded(col, dark);
            }
        }
        int c = flat.LastIndexOf("_c", StringComparison.Ordinal);
        if (c > 0 && int.TryParse(flat.Substring(c + 2), out _))
            return Get(flat.Substring(0, c) + (folded ? "_folded" : ""));
        return null;
    }
    private static Sprite Folded(Color32 col, Color32 dark)
    {
        // a little stack of folded clothes seen from the 3/4 view: a lit top face and a shaded front side
        // showing the two folded layers, tied with a ribbon
        Color32 Shade(Color32 c, float k) => new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), 255);
        Color32 Lift(Color32 c, float k) => new Color32((byte)Mathf.Min(255, c.r + (255 - c.r) * k), (byte)Mathf.Min(255, c.g + (255 - c.g) * k), (byte)Mathf.Min(255, c.b + (255 - c.b) * k), 255);
        return Make(16, 16, 16, p =>
        {
            // lying flat: a big top face and only a thin front edge
            p.Box(1, 3, 14, 10, col, Outline);
            p.HLine(2, 13, 4, dark);                              // thin front edge
            p.HLine(2, 13, 5, Shade(dark, 0.75f));
            p.Rect(2, 6, 12, 6, col);                             // top face
            p.HLine(2, 13, 11, Lift(col, 0.35f));                 // lit back edge
            p.HLine(3, 12, 8, Lift(col, 0.15f));                  // the fold
            p.VLine(2, 6, 11, Lift(col, 0.2f));
            // ribbon over the top and the front edge
            p.VLine(8, 6, 11, C(250, 230, 120));
            p.VLine(8, 4, 5, C(205, 180, 80));
        });
    }

    private static Sprite Stain()
    {
        return Make(16, 16, 16, p =>
        {
            var s = C(120, 80, 40, 230);
            p.Circle(6, 7, 2.6f, s);
            p.Circle(9, 6, 1.8f, s);
            p.Circle(10, 10, 1.5f, s);
            p.Set(4, 10, s);
            p.Set(12, 5, s);
            p.Set(7, 3, s);
        });
    }

    private static Sprite Broken()
    {
        return Make(16, 16, 16, p =>
        {
            var red = C(230, 40, 40);
            for (int i = 2; i < 14; i++)
            {
                p.Set(i, i, red);
                p.Set(i + 1, i, red);
                p.Set(15 - i, i, red);
                p.Set(14 - i, i, red);
            }
        });
    }

    /// <summary>Workshop back wall (1 unit high): white subway tiles with grey grout, a metal trim on top and a
    /// grey skirting board at the floor, with a thin shadow line where the wall meets the floor.</summary>
    private static Sprite WorkshopWall(int unitsW)
    {
        int w = unitsW * 16, h = 16;
        return Make(w, h, 16, p =>
        {
            var tile = C(226, 232, 234); var grout = C(192, 202, 206); var lit = C(242, 246, 247);
            p.Rect(0, 4, w, 11, tile);
            for (int row = 0; row < 3; row++)
            {
                int y0 = 4 + row * 4 - 1;
                if (row > 0) p.HLine(0, w - 1, y0, grout);
                int off = row % 2 == 0 ? 0 : 5;
                for (int x = off; x < w; x += 10) p.VLine(x, y0 + 1, Mathf.Min(y0 + 3, 14), grout);
                for (int x = off + 1; x < w; x += 10) p.HLine(x, Mathf.Min(x + 3, w - 1), Mathf.Min(y0 + 3, 14), lit); // glaze
            }
            p.HLine(0, w - 1, 15, C(150, 160, 168));   // metal trim on top
            p.HLine(0, w - 1, 14, C(180, 188, 194));
            p.Rect(0, 1, w, 2, C(120, 126, 132));      // skirting board
            p.HLine(0, w - 1, 3, C(150, 156, 162));
            p.HLine(0, w - 1, 0, C(70, 74, 80));       // where it meets the floor
        });
    }

    /// <summary>Front desk back wall (1 unit high): sage-green wallpaper with a faint stripe above, a walnut wainscot
    /// with panels and a chair rail below, a skirting board and a crown moulding: clearly a wall, and the yellow
    /// sign text stays readable on it.</summary>
    private static Sprite FrontWall(int unitsW)
    {
        int w = unitsW * 16, h = 16;
        return Make(w, h, 16, p =>
        {
            var paper = C(98, 128, 120); var stripe = C(90, 118, 111); var dot = C(112, 142, 133);
            p.Rect(0, 8, w, 6, paper);
            for (int x = 0; x < w; x += 6) p.VLine(x, 8, 13, stripe);
            for (int x = 3; x < w; x += 12) { p.Set(x, 11, dot); p.Set(x + 6, 9, dot); }
            p.HLine(0, w - 1, 15, C(190, 165, 130));   // crown moulding
            p.HLine(0, w - 1, 14, C(70, 92, 86));      // its shadow on the paper
            // wainscot: walnut panels
            p.Rect(0, 3, w, 4, C(140, 98, 66));
            for (int x = 0; x < w; x += 20) { p.VLine(x, 3, 6, C(110, 76, 50)); p.VLine(x + 1, 3, 6, C(165, 120, 84)); }
            p.HLine(0, w - 1, 7, C(178, 132, 92));     // chair rail
            p.HLine(0, w - 1, 6, C(105, 72, 48));
            p.Rect(0, 1, w, 2, C(88, 58, 40));         // skirting board
            p.HLine(0, w - 1, 0, C(55, 38, 28));
        });
    }

    private static Sprite WallClock()
    {
        return Make(11, 11, 16, p =>
        {
            p.Circle(5f, 5f, 5.3f, Outline);
            p.Circle(5f, 5f, 4.3f, C(245, 240, 225));
            p.Set(5, 9, Outline); p.Set(5, 1, Outline); p.Set(1, 5, Outline); p.Set(9, 5, Outline); // 12 3 6 9
            // the hands are their own sprites (WallClock turns them)
        });
    }

    /// <summary>A clock hand, 1 px wide, pivot at its foot (the clock's centre).</summary>
    private static Sprite ClockHand(int length, Color32 col)
    {
        var tex = new Texture2D(1, length + 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[length + 1];
        for (int i = 0; i < px.Length; i++) px[i] = col;
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, length + 1), new Vector2(0.5f, 0.5f / (length + 1)), 16, 0, SpriteMeshType.FullRect);
    }

    /// <summary>A chalk price board: a shirt, a T-shirt and lines of prices.</summary>
    private static Sprite PriceBoard()
    {
        return Make(26, 12, 16, p =>
        {
            p.Box(0, 0, 26, 12, C(52, 80, 66), C(120, 84, 52));
            p.Rect(1, 10, 24, 1, C(150, 108, 70));
            var chalk = C(235, 238, 230); var dim = C(150, 175, 160); var gold = C(250, 215, 110);
            // title line
            p.HLine(3, 12, 8, chalk);
            // items: icon + dotted line + price
            for (int row = 0; row < 3; row++)
            {
                int y = 6 - row * 2;
                p.Set(3, y, row == 1 ? C(220, 90, 80) : C(150, 190, 240)); p.Set(4, y, row == 1 ? C(220, 90, 80) : C(150, 190, 240));
                for (int x = 6; x < 18; x += 2) p.Set(x, y, dim);
                p.HLine(19, 22, y, gold);
            }
        });
    }

    /// <summary>A shop poster: a little washing machine with bubbles on a sky-blue card.</summary>
    private static Sprite Poster()
    {
        return Make(10, 12, 16, p =>
        {
            p.Box(0, 0, 10, 12, C(150, 205, 235), Outline);
            p.Box(2, 1, 6, 7, C(245, 245, 245), C(90, 100, 115)); // the washer
            p.HLine(3, 6, 6, C(150, 160, 175));                    // control strip
            p.Set(6, 6, C(230, 90, 80));
            p.Rect(4, 2, 2, 3, C(70, 140, 210));                    // drum window
            p.Set(3, 3, C(120, 180, 230)); p.Set(6, 3, C(120, 180, 230));
            p.Set(2, 10, C(255, 255, 255)); p.Set(4, 9, C(255, 255, 255)); p.Set(7, 10, C(255, 255, 255)); p.Set(8, 9, C(255, 255, 255)); // bubbles
        });
    }

    /// <summary>A plank shelf with detergent bottles and boxes, on two brackets.</summary>
    private static Sprite WallShelf()
    {
        return Make(28, 11, 16, p =>
        {
            p.Rect(0, 2, 28, 2, C(150, 105, 65)); p.HLine(0, 27, 3, C(185, 140, 95)); p.HLine(0, 27, 1, Outline);
            p.VLine(3, 0, 1, Outline); p.VLine(24, 0, 1, Outline); // brackets
            p.Box(2, 4, 5, 7, C(70, 150, 220), Outline);   p.Rect(3, 6, 3, 2, C(240, 245, 250)); // detergent
            p.Box(8, 4, 4, 5, C(240, 190, 60), Outline);   p.Set(9, 6, C(255, 240, 180));         // softener
            p.Box(13, 4, 6, 4, C(230, 110, 90), Outline);  p.HLine(14, 17, 6, C(250, 200, 180));  // powder box
            p.Box(20, 4, 3, 6, C(150, 220, 170), Outline); p.Set(21, 10, Outline);                 // spray
            p.Box(23, 4, 4, 4, C(245, 245, 245), Outline);                                         // pegs box
        });
    }

    private static Sprite NoticeBoard()
    {
        return Make(20, 12, 16, p =>
        {
            p.Box(0, 0, 20, 12, C(196, 150, 100), C(110, 76, 48));
            p.Rect(2, 4, 5, 6, C(250, 250, 240)); p.Set(4, 9, C(220, 60, 60));   // notes with pins
            p.Rect(8, 2, 5, 5, C(255, 240, 150)); p.Set(10, 6, C(60, 120, 220));
            p.Rect(14, 5, 4, 5, C(200, 230, 255)); p.Set(15, 9, C(60, 170, 90));
            for (int x = 3; x < 6; x++) { p.Set(x, 7, C(170, 170, 170)); p.Set(x, 5, C(170, 170, 170)); }
            p.HLine(9, 11, 4, C(170, 150, 90));
        });
    }

    private static Sprite WallWindow()
    {
        return Make(18, 11, 16, p =>
        {
            p.Box(0, 0, 18, 11, C(170, 215, 240), C(235, 235, 235));
            p.Rect(1, 1, 16, 3, C(200, 232, 248));            // lighter towards the bottom
            p.VLine(9, 1, 9, C(235, 235, 235)); p.HLine(1, 16, 5, C(235, 235, 235)); // muntins
            p.Set(3, 8, C(255, 255, 255)); p.Set(4, 7, C(255, 255, 255)); p.Set(12, 8, C(255, 255, 255));
            p.HLine(0, 17, 0, C(120, 120, 130));              // sill shadow
            p.Box(0, 10, 18, 1, Outline, Outline);
        });
    }

    private static Sprite WallLamp()
    {
        return Make(6, 8, 16, p =>
        {
            p.Rect(2, 0, 2, 3, C(180, 140, 60));                 // bracket
            p.Box(0, 3, 6, 5, C(255, 225, 140), Outline);        // shade
            p.HLine(1, 4, 6, C(255, 245, 200));
        });
    }

    private static Sprite Floor(int unitsW, int unitsH)
    {
        int w = unitsW * 16, h = unitsH * 16;
        return Make(w, h, 16, p =>
        {
            for (int ty = 0; ty < unitsH; ty++)
                for (int tx = 0; tx < unitsW; tx++)
                {
                    bool alt = (tx + ty) % 2 == 0;
                    var c = alt ? C(236, 228, 212) : C(222, 212, 194);
                    p.Rect(tx * 16, ty * 16, 16, 16, c);
                    p.HLine(tx * 16, tx * 16 + 15, ty * 16, C(205, 195, 178));
                    p.VLine(tx * 16, ty * 16, ty * 16 + 15, C(205, 195, 178));
                }
        });
    }

    // ---------------- Depth helpers / extra sprites ----------------

    private static Sprite Shadow()
    {
        return Make(32, 12, 16, p =>
        {
            for (int j = 0; j < 12; j++)
                for (int i = 0; i < 32; i++)
                {
                    float dx = (i + 0.5f - 16f) / 16f, dy = (j + 0.5f - 6f) / 6f;
                    float d = dx * dx + dy * dy;
                    if (d <= 1f) p.Set(i, j, C(20, 15, 30, d < 0.55f ? 95 : 55));
                }
        });
    }

    private static Sprite Star()
    {
        // a classic five-pointed star like the HUD's: dark outline, yellow at the top going orange at the bottom;
        // 15 px drawn at the old 7 px star's size
        string[] fill =
        {
            "......X......",
            ".....XXX.....",
            ".....XXX.....",
            "....XXXXX....",
            "XXXXXXXXXXXXX",
            ".XXXXXXXXXXX.",
            "..XXXXXXXXX..",
            "...XXXXXXX...",
            "...XXXXXXX...",
            "..XXXXXXXXX..",
            "..XXXX.XXXX..",
            ".XXX.....XXX.",
            ".X.........X.",
        };
        int n = fill.Length, size = n + 2;
        bool In(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && fill[y][x] == 'X'; // y: row from the top
        var top = C(255, 216, 66);
        var mid = C(252, 192, 48);
        var low = C(238, 150, 34);
        return Make(size, size, 24f * size / 7f, p =>
        {
            for (int y = -1; y <= n; y++)
                for (int x = -1; x <= n; x++)
                {
                    int px = x + 1, py = size - 2 - y; // to the canvas, y up
                    if (In(x, y)) p.Set(px, py, y <= 5 ? top : y <= 8 ? mid : low);
                    else if (In(x - 1, y) || In(x + 1, y) || In(x, y - 1) || In(x, y + 1))
                        p.Set(px, py, Outline);
                }
        });
    }

    private static Sprite DefectIcon()
    {
        return Make(10, 10, 24, p =>
        {
            p.Circle(5, 5, 4.9f, Outline);
            p.Circle(5, 5, 4.1f, C(255, 150, 60));
            p.Rect(4, 4, 2, 5, C(255, 255, 255));
            p.Rect(4, 1, 2, 2, C(255, 255, 255));
        });
    }

    /// <summary>Extra table the Fix Bench has below its mat (px): it is deeper towards the front, so the brush
    /// lying there has room. The pivot stays where it was, so the mat and the tools above did not move.</summary>
    public const int FixBenchFront = 5;

    private static Sprite FixBench()
    {
        // 2 x ~1.8 units: the Fix Bench, a work table with a cutting mat in the middle (the cloth goes there).
        // The tools are their own sprites and lie around the mat (see HoldWorkStation): needle in the pin
        // cushion back left, steamer left, sponge front left, brush on the front of the table, detergent spray
        // back right, dye bottle front right. The bench only has the pin cushion; each tool casts its own small shadow.
        const int F = FixBenchFront, H = 24 + F;
        return Make(32, H, 16, new Vector2(0.5f, (12f + F) / H), p =>
        {
            p.Box(0, 0, 32, H, C(170, 130, 190), Outline);
            p.Rect(1, 1, 30, 3, C(120, 90, 140));        // front face (depth)
            p.HLine(1, 30, 4, Outline);
            p.Rect(1, H - 3, 30, 2, C(205, 175, 220));   // lit back edge
            // cutting mat with a grid
            p.Box(9, 7 + F, 15, 11, C(120, 175, 150), C(80, 125, 105));
            for (int x = 12; x < 23; x += 3) p.VLine(x, 8 + F, 16 + F, C(140, 195, 170));
            for (int y = 10; y < 17; y += 3) p.HLine(10, 22, y + F, C(140, 195, 170));
            // pin cushion (back left)
            p.Circle(5f, 18f + F, 2.3f, C(140, 100, 160));   // its shadow on the bench (down right)
            p.Circle(4f, 19f + F, 2.3f, C(220, 70, 70));
            p.Circle(4.6f, 18.4f + F, 1.4f, C(170, 45, 50)); // shaded lower right
            p.Circle(3.6f, 19.6f + F, 1.3f, C(220, 70, 70));
            p.Set(3, 20 + F, C(250, 140, 130));              // lit top left
            p.Set(2, 20 + F, C(250, 230, 120)); p.Set(5, 19 + F, C(250, 250, 250)); p.Set(4, 21 + F, C(120, 200, 255)); // pin heads
        });
    }

    // Fix Bench tools, drawn in 3/4 view like everything else: standing ones have a lit left side, a shaded right
    // side and a darker foot; lying ones show their top face and, under it, their front side (their thickness).

    /// <summary>Detergent spray (blue), standing: shoulder, white trigger head, nozzle to the left.</summary>
    private static Sprite SprayBottle()
    {
        return Make(8, 13, 16, p =>
        {
            var blue = C(80, 170, 230); var lit = C(160, 215, 248); var dark = C(45, 120, 180);
            p.Box(1, 0, 7, 9, blue, Outline);
            p.VLine(2, 1, 7, lit);                    // lit left side
            p.VLine(6, 1, 7, dark);                   // shaded right side
            p.HLine(2, 6, 1, dark);                   // foot
            p.Rect(3, 3, 3, 3, C(240, 248, 252));     // label
            p.VLine(5, 3, 5, C(200, 215, 225));       // label in the shade
            p.Set(3, 4, blue); p.Set(4, 4, blue);
            p.Box(2, 8, 5, 2, C(60, 140, 200), Outline); // shoulder / neck
            p.Box(2, 9, 5, 4, C(245, 245, 248), Outline); // trigger head
            p.HLine(3, 4, 11, C(255, 255, 255));      // its lit top
            p.Set(5, 10, C(195, 195, 205)); p.Set(5, 11, C(195, 195, 205));
            p.Rect(0, 11, 2, 1, Outline);             // nozzle
            p.Set(6, 8, C(190, 190, 200));            // trigger
        });
    }

    /// <summary>Kitchen sponge lying flat: yellow top with pores, its front side shows the yellow and the green
    /// scrub layer.</summary>
    private static Sprite Sponge()
    {
        return Make(9, 7, 16, p =>
        {
            p.Box(0, 0, 9, 7, C(240, 210, 80), Outline);
            p.Rect(1, 3, 7, 3, C(250, 222, 100));     // top face
            p.HLine(1, 7, 5, C(255, 238, 150));       // lit back edge of the top
            p.Set(2, 4, C(220, 185, 60)); p.Set(5, 3, C(220, 185, 60)); p.Set(6, 5, C(220, 185, 60));
            p.HLine(1, 7, 2, C(205, 170, 55));        // front side: yellow
            p.HLine(1, 7, 1, C(70, 145, 80));         // front side: green scrub pad
            p.HLine(1, 7, 0, Outline);
        });
    }

    /// <summary>Handheld garment steamer standing on its steam plate: lit left side, water window, handle.</summary>
    private static Sprite Steamer()
    {
        return Make(8, 11, 16, p =>
        {
            p.Box(0, 0, 8, 3, C(140, 145, 160), Outline);   // steam plate (its side)
            p.HLine(1, 6, 2, C(185, 190, 205));             // its lit top
            p.Box(1, 2, 6, 6, C(240, 240, 246), Outline);   // body
            p.VLine(2, 3, 6, C(255, 255, 255));             // lit side
            p.VLine(5, 3, 6, C(200, 200, 212));             // shaded side
            p.Rect(3, 4, 2, 2, C(120, 200, 240));           // water window
            p.Box(2, 7, 4, 4, C(90, 90, 104), Outline);     // handle
            p.Set(3, 9, C(130, 130, 145));                  // lit handle
            p.Set(3, 8, C(60, 60, 70)); p.Set(4, 8, C(60, 60, 70)); // grip hole
        });
    }

    /// <summary>Fabric dye, standing: a brown glass dropper bottle with a shine, a coloured label, the cap and bulb.</summary>
    private static Sprite DyeBottle()
    {
        return Make(6, 11, 16, p =>
        {
            p.Box(0, 0, 6, 7, C(150, 90, 50), Outline);
            p.VLine(1, 1, 5, C(195, 130, 80));        // lit glass
            p.VLine(4, 1, 5, C(105, 60, 32));         // shaded glass
            p.Set(1, 5, C(240, 200, 160));            // shine
            p.Rect(1, 2, 4, 2, C(230, 80, 120));      // label: the dye colour
            p.VLine(4, 2, 3, C(175, 55, 90));
            p.Box(1, 6, 4, 3, C(60, 55, 68), Outline); // cap
            p.Set(2, 7, C(105, 100, 115));
            p.Rect(2, 9, 2, 2, C(240, 240, 240));     // dropper bulb
            p.Set(3, 9, C(200, 200, 205));
        });
    }

    /// <summary>A small pixel shadow under a tool standing on a table (tinted and scaled by the tool).</summary>
    private static Sprite ToolShadow()
    {
        return Make(8, 3, 16, p =>
        {
            var c = C(255, 255, 255);
            p.HLine(0, 7, 1, c);
            p.HLine(1, 6, 0, c);
            p.HLine(1, 6, 2, c);
        });
    }

    /// <summary>Mold: grey-green fuzzy blotches with dark spores (left wet in the washer).</summary>
    private static Sprite MarkMold()
    {
        return Make(16, 16, 16, p =>
        {
            var m = C(110, 140, 85, 200);
            var d = C(55, 80, 45, 235);
            p.Circle(5.5f, 9f, 2.2f, m); p.Circle(10f, 6f, 2.6f, m); p.Circle(10.5f, 10.5f, 1.5f, m); p.Circle(6.5f, 5f, 1.3f, m);
            p.Set(5, 9, d); p.Set(6, 10, d); p.Set(10, 6, d); p.Set(9, 5, d); p.Set(11, 7, d); p.Set(10, 11, d); p.Set(7, 5, d);
            p.Set(4, 8, d); p.Set(12, 5, d);
        });
    }

    /// <summary>Iron scorch: a brown iron-shaped burn with a hole burnt through in the middle.</summary>
    private static Sprite MarkScorch()
    {
        return Make(16, 16, 16, p =>
        {
            var light = C(170, 110, 50, 200);
            var dark = C(95, 55, 25, 235);
            // iron shape: pointy at the top
            for (int y = 4; y < 12; y++)
            {
                int half = Mathf.Min(4, (12 - y + 1) / 2 + 1);
                p.HLine(8 - half, 7 + half, y, light);
            }
            p.Circle(8f, 7f, 2f, dark);
            p.Rect(7, 6, 2, 2, C(35, 25, 20, 255)); // the hole
        });
    }

    /// <summary>Dryer overheat: singed grey-brown edges and two small holes.</summary>
    private static Sprite MarkSinge()
    {
        return Make(16, 16, 16, p =>
        {
            var soot = C(90, 80, 75, 170);
            var burn = C(120, 70, 35, 220);
            p.Circle(5f, 10f, 2.4f, soot); p.Circle(11f, 6f, 2.6f, soot);
            p.Circle(5f, 10f, 1.3f, burn); p.Circle(11f, 6f, 1.5f, burn);
            p.Set(5, 10, C(35, 25, 20)); p.Set(11, 6, C(35, 25, 20)); p.Set(12, 6, C(35, 25, 20));
        });
    }

    /// <summary>Wrinkles: dark crease lines with a light edge.</summary>
    private static Sprite MarkWrinkle()
    {
        return Make(16, 16, 16, p =>
        {
            var crease = C(0, 0, 0, 85);
            var lit = C(255, 255, 255, 90);
            int[,] lines = { { 4, 11, 1 }, { 5, 8, -1 }, { 6, 5, 1 } };
            for (int l = 0; l < 3; l++)
            {
                int x0 = lines[l, 0], y = lines[l, 1], dir = lines[l, 2];
                for (int i = 0; i < 8; i++)
                {
                    int yy = y + ((i / 2) % 2 == 0 ? 0 : dir);
                    p.Set(x0 + i, yy, crease);
                    p.Set(x0 + i, yy + 1, lit);
                }
            }
        });
    }

    private static Sprite CounterH()
    {
        // 7 x 1.75 units: a deep top (17 px) so a cloth sits on it with a margin all round
        return Make(112, 28, 16, p =>
        {
            p.Box(0, 0, 112, 28, C(150, 95, 60), Outline);
            p.Rect(1, 1, 110, 8, C(115, 70, 45));       // front face
            p.HLine(1, 110, 1, C(92, 56, 36));          // darker bottom of the face
            p.HLine(1, 110, 9, Outline);
            p.Rect(1, 10, 110, 16, C(185, 130, 85));    // top surface
            p.HLine(1, 110, 25, C(215, 165, 115));      // highlight
            for (int x = 22; x < 111; x += 22) p.VLine(x, 1, 8, C(95, 60, 40));
            // bell at the left end (the customers' line starts there and runs right)
            p.Circle(4.5f, 19, 2.2f, C(240, 200, 60));
            p.Rect(2, 16, 6, 1, Outline);
        });
    }

    /// <summary>The Pickup counter: shorter (5 units), a green band on the front face, its own bell at the left end.</summary>
    private static Sprite CounterPickup()
    {
        return Make(80, 28, 16, p =>
        {
            p.Box(0, 0, 80, 28, C(150, 95, 60), Outline);
            p.Rect(1, 1, 78, 8, C(115, 70, 45));        // front face
            p.HLine(1, 78, 1, C(92, 56, 36));
            p.Rect(1, 4, 78, 2, C(90, 160, 95));        // green band = pickup
            p.HLine(1, 78, 9, Outline);
            p.Rect(1, 10, 78, 16, C(185, 130, 85));     // top surface
            p.HLine(1, 78, 25, C(215, 165, 115));
            for (int x = 20; x < 79; x += 20) p.VLine(x, 1, 8, C(95, 60, 40));
            p.Circle(4.5f, 19, 2.2f, C(240, 200, 60));
            p.Rect(2, 16, 6, 1, Outline);
        });
    }


    /// <summary>Frames of the street entrance's glass sliding door (0 = closed ... EntranceDoorFrames-1 = open).</summary>
    public const int EntranceDoorFrames = 8;

    /// <summary>
    /// Street entrance: automatic glass sliding door in the bottom wall, standing on its track.
    /// Layout (56 px): post | fixed side panel | opening (24 px) | fixed side panel | post. The two moving leaves
    /// meet in the middle when closed and slide sideways in front of the fixed side panels when open, keeping their
    /// full width (so it reads as sliding, not shrinking). Brushed aluminium frame, a motion sensor in the lintel
    /// (amber closed, green open), glass with a lighter top, reflections, a frosted safety band, kick plates and
    /// pull bars on the meeting edges.
    /// </summary>
    private static Sprite EntranceDoor(int frame)
    {
        float t = frame / (float)(EntranceDoorFrames - 1);
        int slide = Mathf.RoundToInt(12f * t * t * (3f - 2f * t)); // ease in and out
        return Make(56, 22, 16, p =>
        {
            Color32 alu = C(168, 178, 190), aluDark = C(112, 120, 136), aluLit = C(222, 230, 238);
            Color32 glassTop = C(206, 236, 250, 220), glassMid = C(152, 208, 238, 200), glassLow = C(124, 186, 226, 200);
            Color32 sideTop = C(196, 226, 242, 170), sideLow = C(140, 190, 222, 150);
            Color32 shine = C(248, 253, 255, 230), frost = C(230, 242, 248, 210);

            // track in the floor, along the whole door
            p.Rect(3, 0, 50, 4, Outline);
            p.Rect(4, 1, 48, 2, aluDark);
            p.HLine(4, 51, 2, alu);
            p.HLine(4, 51, 3, aluLit);
            for (int x = 6; x < 51; x += 5) p.Set(x, 1, aluLit); // screws

            // fixed side panels (behind the moving leaves)
            foreach (int x0 in new[] { 4, 40 })
            {
                p.Box(x0, 4, 12, 16, aluDark, Outline);
                for (int y = 6; y < 18; y++)
                    for (int x = x0 + 2; x < x0 + 10; x++) p.Set(x, y, y >= 13 ? sideTop : sideLow);
                p.Rect(x0 + 1, 5, 10, 1, alu);
                p.Set(x0 + 3, 15, shine);
                p.Set(x0 + 4, 16, shine);
            }

            // the moving leaves
            void Leaf(int x0, bool left)
            {
                const int w = 12, y0 = 4, h = 16;
                for (int y = y0; y < y0 + h; y++)
                    for (int x = x0; x < x0 + w; x++)
                    {
                        bool outerEdge = y == y0 || (left ? x == x0 : x == x0 + w - 1);
                        bool edge = outerEdge || x == x0 || x == x0 + w - 1 || y == y0 + h - 1;
                        bool frame = x == x0 + 1 || x == x0 + w - 2 || y == y0 + h - 2 || y <= y0 + 2; // frame, kick plate
                        Color32 c;
                        if (edge) c = outerEdge ? Outline : aluDark;
                        else if (frame) c = y == y0 + 2 ? aluLit : alu;
                        else c = y >= y0 + h - 5 ? glassTop : y >= y0 + 7 ? glassMid : glassLow;
                        p.Set(x, y, c);
                    }
                for (int i = 0; i < 4; i++) p.Set(x0 + 3 + i, y0 + 7 + i, shine);   // reflections
                for (int i = 0; i < 2; i++) p.Set(x0 + 3 + i, y0 + 4 + i, shine);
                for (int x = x0 + 2; x < x0 + w - 2; x++) if ((x - x0) % 3 != 0) p.Set(x, y0 + 9, frost); // safety band
                int bx = left ? x0 + w - 3 : x0 + 2;                                                     // pull bar
                for (int y = y0 + 5; y <= y0 + 9; y++) p.Set(bx, y, aluDark);
                p.Set(bx, y0 + 9, aluLit);
            }
            Leaf(16 - slide, true);
            Leaf(28 + slide, false);

            // lintel with the motion sensor
            p.HLine(3, 52, 21, Outline);
            p.HLine(4, 51, 20, aluLit);
            p.HLine(4, 51, 19, alu);
            p.Box(25, 18, 6, 4, C(78, 82, 96), Outline);
            p.HLine(26, 29, 20, C(104, 108, 122));
            Color32 led = frame > 0 ? C(120, 235, 130) : C(255, 196, 70);
            p.Set(27, 19, led);
            p.Set(28, 19, led);

            // posts at both ends
            foreach (int x in new[] { 0, 52 })
            {
                p.Box(x, 0, 4, 22, alu, Outline);
                p.VLine(x + 1, 1, 20, aluLit);
                p.VLine(x + 2, 1, 20, alu);
                p.VLine(x == 0 ? 3 : 52, 4, 18, aluDark);
                p.HLine(x + 1, x + 2, 1, aluDark);
                p.HLine(x + 1, x + 2, 20, aluLit);
            }
        });
    }

    private static Sprite DoorSprite()
    {
        return Make(16, 30, 16, p =>
        {
            p.Box(0, 0, 16, 30, C(120, 80, 55), Outline);
            p.Box(2, 2, 12, 26, C(165, 115, 75), Outline);
            p.Rect(3, 16, 10, 10, C(190, 220, 235));
            p.Circle(11.5f, 11, 1.3f, C(240, 200, 60));
        });
    }



    /// <summary>Door set in the back wall, with a frame and a step.</summary>
    /// <summary>Frames of the swing door between the rooms: frame SwingDoorClosed is shut; above it the leaves swing
    /// away (into the corridor), below it towards the viewer (out into the front desk), the ends fully open.</summary>
    public const int SwingDoorFrames = 11, SwingDoorClosed = 5;
    /// <summary>Swing door sprite: pixel rows below the floor line (room for leaves swinging out towards you), height.</summary>
    public const int SwingDoorFloor = 7, SwingDoorH = 27;

    /// <summary>A café double swing door (half height, as tall as the wall) at the front desk end of the corridor
    /// through the wall: two teal leaves on spring hinges, each with a brass porthole, a steel kick plate and push
    /// plate, between two short wooden posts. No header: the corridor is open on top (cutaway view).</summary>
    /// <param name="front">the layer in front of whoever is in the corridor (posts, leaves swung out towards you);
    /// otherwise the layer behind them (leaves shut or swung away into the corridor)</param>
    private static Sprite SwingDoor(int frame, bool front)
    {
        float a = (frame - SwingDoorClosed) / (float)SwingDoorClosed; // -1 (towards the viewer) .. 1 (away)
        const int LeafW = 11, LeafH = 16, Floor = SwingDoorFloor;

        // one leaf as seen straight on, x = 0 at its hinge
        var leaf = new Painter(LeafW, LeafH);
        {
            Color32 body = C(86, 146, 148), lit = C(118, 178, 174), dark = C(64, 114, 120);
            Color32 steel = C(178, 186, 198), steelLit = C(218, 226, 236), steelDark = C(128, 136, 150);
            leaf.Box(0, 0, LeafW, LeafH, body, Outline);
            leaf.VLine(1, 1, LeafH - 2, lit);
            leaf.VLine(LeafW - 2, 1, LeafH - 2, dark);
            leaf.HLine(1, LeafW - 2, LeafH - 2, lit);
            leaf.Rect(1, 1, LeafW - 2, 3, steel);                  // kick plate
            leaf.HLine(1, LeafW - 2, 3, steelLit);
            leaf.HLine(1, LeafW - 2, 1, steelDark);
            leaf.Rect(LeafW - 3, 5, 1, 3, steelLit);               // push plate
            leaf.Circle(5.5f, 10f, 3.3f, Outline);                 // porthole
            leaf.Circle(5.5f, 10f, 2.7f, C(206, 172, 88));
            leaf.Circle(5.5f, 10f, 1.9f, C(150, 206, 230));
            leaf.Set(4, 11, C(236, 248, 255));
            leaf.Set(5, 10, C(120, 180, 214));
        }

        return Make(28, SwingDoorH, 16, p =>
        {
            if (!front)
            {
                p.Rect(3, Floor - 1, 22, 2, C(150, 112, 78));     // threshold
                p.HLine(3, 24, Floor, C(178, 138, 98));
            }

            // the two leaves, turned on their hinges: narrower (foreshortened), the free edge rising when it swings
            // away and dropping when it swings towards you (3/4 view), darker turned away, lighter turned to you
            if (front == (a < 0f))
            {
                float th = Mathf.Abs(a) * 74f * Mathf.Deg2Rad;
                int w = Mathf.Max(3, Mathf.RoundToInt(LeafW * Mathf.Cos(th)));
                float lift = a >= 0f ? Mathf.Sin(th) * 3.2f : -Mathf.Sin(th) * 6.5f;
                float shade = a >= 0f ? 1f - 0.38f * Mathf.Sin(th) : 1f + 0.12f * Mathf.Sin(th);
                foreach (bool left in new[] { true, false })
                {
                    int hinge = left ? 3 : 24;
                    for (int j = 0; j < w; j++)
                    {
                        int sx = Mathf.Min(LeafW - 1, j * LeafW / w);
                        if (j == w - 1) sx = LeafW - 1; // keep the free edge's outline
                        int dy = Mathf.RoundToInt(lift * (j + 0.5f) / w);
                        int x = left ? hinge + j : hinge - j;
                        for (int sy = 0; sy < LeafH; sy++)
                        {
                            var c = leaf.Px[sy * LeafW + sx];
                            if (c.a == 0) continue;
                            if (!(c.r == Outline.r && c.g == Outline.g && c.b == Outline.b))
                                c = new Color32((byte)Mathf.Min(255, c.r * shade), (byte)Mathf.Min(255, c.g * shade), (byte)Mathf.Min(255, c.b * shade), 255);
                            p.Set(x, Floor + sy + dy, c);
                        }
                    }
                }
            }

            // short posts with a brass cap (the hinges)
            if (front)
                foreach (int x in new[] { 0, 25 })
                {
                    p.Box(x, Floor - 1, 3, LeafH + 3, C(110, 74, 50), Outline);
                    p.VLine(x + 1, Floor, Floor + LeafH, x == 0 ? C(140, 98, 66) : C(92, 60, 40));
                    p.HLine(x, x + 2, Floor + LeafH + 1, C(206, 172, 88));
                    p.Set(x + 1, Floor + LeafH + 1, C(240, 214, 130));
                }
        });
    }

    /// <summary>The short corridor through the wall between the rooms (seen from above, open on top): a plank floor
    /// with the cut wall's shadow along both sides. w x h pixels.</summary>
    /// <summary>Corridor sprite height in pixels: from the door line up to where the workshop floor starts.</summary>
    public const int CorridorH = 19;

    private static Sprite Corridor()
    {
        const int w = 22, h = CorridorH;
        return Make(w, h, 16, p =>
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool seam = y % 5 == 4;
                    Color32 c = seam ? C(118, 86, 62) : ((y / 5 + x / 7) % 2 == 0 ? C(158, 120, 88) : C(150, 113, 82));
                    p.Set(x, y, c);
                }
            // shadow of the wall's cut edges
            p.VLine(0, 0, h - 1, C(70, 54, 46));
            p.VLine(w - 1, 0, h - 1, C(70, 54, 46));
            p.VLine(1, 0, h - 1, C(112, 84, 64));
            p.VLine(w - 2, 0, h - 1, C(112, 84, 64));
        });
    }

    /// <summary>A doormat in the workshop in front of the corridor down to the front desk: coir mat with a border and
    /// two arrows pointing down.</summary>
    private static Sprite DoorMat()
    {
        return Make(24, 9, 16, p =>
        {
            p.Box(0, 0, 24, 9, C(150, 108, 64), Outline);
            p.Rect(2, 2, 20, 5, C(176, 132, 82));
            for (int x = 2; x < 22; x += 2) p.Set(x, 4, C(160, 118, 72));
            foreach (int cx in new[] { 8, 15 })
            {
                p.HLine(cx - 2, cx + 2, 5, C(96, 66, 42));
                p.HLine(cx - 1, cx + 1, 4, C(96, 66, 42));
                p.Set(cx, 3, C(96, 66, 42));
            }
        });
    }

    private static Sprite Plant()
    {
        return Make(14, 20, 16, p =>
        {
            // round leaves with a lit top-left and a shaded bottom-right
            p.Circle(7, 12.5f, 5.6f, Outline);
            p.Circle(7, 12.5f, 4.8f, C(70, 145, 72));
            p.Circle(6.2f, 13.4f, 3.8f, C(90, 170, 88));
            p.Circle(5.2f, 14.6f, 2.0f, C(130, 205, 115));
            p.Circle(4.6f, 15.3f, 0.9f, C(185, 235, 160));
            p.Circle(9.6f, 10.4f, 1.5f, C(50, 115, 58));
            p.Circle(4.2f, 10.6f, 1.0f, C(55, 120, 60));
            // pot: rim, lit left side, shaded right side
            p.Box(3, 0, 8, 7, C(190, 110, 70), Outline);
            p.Rect(4, 1, 2, 4, C(215, 140, 95));
            p.Rect(8, 1, 2, 4, C(150, 82, 52));
            p.Box(2, 5, 10, 3, C(205, 125, 82), Outline);
            p.HLine(3, 10, 6, C(225, 150, 105));
        });
    }

    private static Sprite Coffee()
    {
        return Make(20, 22, 16, p =>
        {
            p.Box(0, 0, 20, 12, C(150, 100, 70), Outline);
            p.Rect(1, 1, 18, 4, C(115, 75, 50));
            p.Box(4, 11, 12, 10, C(60, 60, 70), Outline);
            p.Rect(6, 14, 8, 3, C(230, 120, 60));
            p.Box(13, 12, 5, 4, C(245, 245, 240), Outline);
        });
    }

    /// <summary>One frame of a flame (three frames flicker): orange outside, yellow core.</summary>
    private static Sprite Flame(int frame)
    {
        return Make(12, 16, 16, p =>
        {
            var outer = C(235, 90, 30);
            var mid = C(255, 160, 40);
            var core = C(255, 235, 130);
            int lean = frame == 0 ? 0 : frame == 1 ? 1 : -1;
            p.Circle(6, 4.5f, 4.6f, outer);
            p.Circle(6 + lean * 0.5f, 8f, 3.4f, outer);
            p.Circle(6 + lean, 11f, 2.1f, outer);
            p.Set(6 + lean * 2, 14, outer); p.Set(6 + lean * 2, 13, outer);
            p.Set(frame == 2 ? 2 : 9, 10 + frame, outer);
            p.Circle(6, 4.2f, 3.2f, mid);
            p.Circle(6 + lean * 0.5f, 7.5f, 2.2f, mid);
            p.Set(6 + lean, 10, mid);
            p.Circle(6, 3.8f, 1.8f, core);
            p.Set(6, 6, core);
        });
    }

    /// <summary>A cardboard box of bag rolls (empty: just the open box).</summary>
    private static Sprite BagSupplyArt(bool full)
    {
        return Make(18, 18, 16, p =>
        {
            var card = C(200, 160, 105);
            var dark = C(160, 120, 75);
            // rolls sticking out of the top
            if (!full) p.Rect(1, 10, 16, 1, C(90, 65, 40)); // the dark inside of the empty box
            for (int i = 0; full && i < 3; i++)
            {
                int x = 1 + i * 5;
                p.Box(x, 10, 6, 6 + (i == 1 ? 2 : 0), C(170, 225, 180), C(70, 150, 85));
                p.Rect(x + 2, 11, 2, 4 + (i == 1 ? 2 : 0), C(240, 225, 190));
            }
            p.Box(0, 0, 18, 12, card, Outline);
            p.HLine(1, 16, 10, dark);
            p.Rect(6, 3, 6, 4, C(250, 245, 230)); // label
            p.HLine(7, 10, 5, edgeGreen);
            p.HLine(7, 9, 4, edgeGreen);
        });
    }
    private static readonly Color32 edgeGreen = new Color32(70, 150, 85, 255);

    /// <summary>A big five-pointed star for the UI (day stars): gold with a light top, dark outline.</summary>
    private static Sprite BigStar()
    {
        const int N = 24;
        return Make(N, N, 16, p =>
        {
            // inside the star = inside the polygon of its 10 points (outer / inner radius)
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? 11.6f : 4.9f;
                pts[i] = new Vector2(11.5f + Mathf.Cos(a) * r, 11f + Mathf.Sin(a) * r);
            }
            bool Inside(float x, float y)
            {
                bool c = false;
                for (int i = 0, j = 9; i < 10; j = i++)
                {
                    if ((pts[i].y > y) != (pts[j].y > y) &&
                        x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) c = !c;
                }
                return c;
            }
            var gold = C(255, 205, 60);
            var light = C(255, 235, 140);
            var dark = C(225, 160, 30);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    if (!Inside(x + 0.5f, y + 0.5f)) continue;
                    bool edge = !Inside(x - 0.5f, y + 0.5f) || !Inside(x + 1.5f, y + 0.5f) || !Inside(x + 0.5f, y - 0.5f) || !Inside(x + 0.5f, y + 1.5f);
                    p.Set(x, y, edge ? Outline : y > 13 ? light : y < 8 ? dark : gold);
                }
        });
    }

    /// <summary>White rounded chip under an order number (tinted with the order's colour).</summary>
    private static Sprite TagChip()
    {
        return Make(12, 7, 16, p =>
        {
            p.Rect(1, 0, 10, 7, C(255, 255, 255));
            p.VLine(0, 1, 5, C(255, 255, 255));
            p.VLine(11, 1, 5, C(255, 255, 255));
        });
    }

    /// <summary>The Bag Hooks: a wooden bar on two legs with three hooks.</summary>
    private static Sprite BagRack()
    {
        return Make(36, 22, 16, p =>
        {
            var wood = C(150, 100, 60);
            var dark = C(110, 70, 40);
            p.Box(1, 0, 3, 21, wood, Outline);    // left leg
            p.Box(32, 0, 3, 21, wood, Outline);   // right leg
            p.Box(0, 18, 36, 4, wood, Outline);   // top bar
            p.HLine(1, 34, 19, dark);
            p.Rect(0, 0, 5, 2, dark); p.Rect(31, 0, 5, 2, dark); // feet
            foreach (int x in new[] { 7, 18, 29 })  // hooks, 11 px apart (the bags hang from them)
            {
                p.VLine(x, 15, 17, C(190, 195, 205));
                p.Set(x + 1, 15, C(190, 195, 205));
            }
        });
    }

    /// <summary>A red fire extinguisher (black hose, silver valve).</summary>
    private static Sprite Extinguisher()
    {
        return Make(10, 16, 16, p =>
        {
            p.Box(2, 0, 6, 12, C(215, 45, 40), Outline);
            p.VLine(3, 1, 10, C(240, 110, 100));          // shine
            p.Rect(3, 4, 4, 3, C(245, 245, 240));          // label
            p.HLine(4, 5, 5, C(215, 45, 40));
            p.Box(3, 11, 4, 3, C(190, 195, 205), Outline); // valve
            p.HLine(6, 9, 14, Outline);                    // handle
            p.VLine(8, 6, 13, C(50, 50, 55));              // hose
            p.Set(9, 6, C(50, 50, 55));
        });
    }

    /// <summary>The extinguisher's stand: a small post with a red "FIRE" plate on top.</summary>
    private static Sprite ExtinguisherStand()
    {
        return Make(14, 20, 16, p =>
        {
            p.Box(1, 0, 12, 3, C(120, 125, 135), Outline);  // base
            p.Box(5, 2, 4, 12, C(160, 165, 175), Outline);  // post
            p.Box(1, 13, 12, 7, C(215, 45, 40), Outline);   // plate
            // a little flame on the plate
            p.Circle(7, 16, 2.2f, C(255, 235, 130));
            p.Set(7, 19, C(255, 235, 130));
            p.Set(7, 15, C(255, 160, 40)); p.Set(6, 16, C(255, 160, 40)); p.Set(8, 16, C(255, 160, 40));
        });
    }

    /// <summary>The breaker box: a grey metal box on a post, a lightning sign, a lamp (a child) and the lever's
    /// slot (the lever is a child that moves up and down in it).</summary>
    private static Sprite BreakerBox()
    {
        return Make(14, 20, 16, p =>
        {
            p.Box(2, 0, 10, 3, C(110, 115, 125), Outline);  // foot
            p.Box(5, 2, 4, 6, C(150, 155, 165), Outline);   // post
            p.Box(1, 6, 12, 14, C(170, 176, 186), Outline); // box
            p.VLine(2, 7, 18, C(205, 210, 218));             // lit left side
            p.VLine(11, 7, 18, C(135, 140, 152));            // shaded right side
            p.HLine(2, 11, 18, C(205, 210, 218));            // lit top edge
            p.Rect(7, 7, 4, 7, C(60, 62, 72));               // the lever's slot
            // lightning sign
            var y = C(250, 210, 60);
            p.Set(4, 11, y); p.Set(3, 10, y); p.Set(4, 10, y); p.Set(5, 10, y); p.Set(4, 9, y); p.Set(3, 8, y);
            p.Set(5, 11, y); p.Set(5, 12, y);
        });
    }

    /// <summary>A small arrow pointing down (white, tinted in code), with a dark outline.</summary>
    private static Sprite GuideArrow()
    {
        return Make(11, 9, 16, p =>
        {
            // the shape: a head (tip at the bottom) and a stem on top; edge pixels are the dark outline
            var mask = new bool[11, 9];
            for (int y = 0; y < 5; y++) for (int x = 5 - y; x <= 5 + y; x++) mask[x, y] = true;
            for (int y = 5; y < 9; y++) for (int x = 3; x <= 7; x++) mask[x, y] = true;
            for (int x = 0; x < 11; x++)
                for (int y = 0; y < 9; y++)
                {
                    if (!mask[x, y]) continue;
                    bool edge = x == 0 || y == 0 || x == 10 || y == 8 || !mask[x - 1, y] || !mask[x + 1, y] || !mask[x, y - 1] || !mask[x, y + 1];
                    p.Set(x, y, edge ? C(40, 30, 20) : x > 5 ? C(205, 205, 205) : C(255, 255, 255));
                }
        });
    }

    /// <summary>A thick puff of steam the size of a cloth (two frames that swirl).</summary>
    private static Sprite SteamPuff(bool alt)
    {
        return Make(16, 14, 16, p =>
        {
            var edge = C(185, 195, 210); var white = C(245, 248, 252); var shade = C(215, 222, 232);
            var puffs = alt
                ? new[] { (4.5f, 6f, 3.8f), (10.5f, 5.5f, 4.2f), (7.5f, 9.5f, 3.6f), (12f, 9f, 2.6f) }
                : new[] { (4f, 7f, 3.5f), (10f, 6f, 4.4f), (8f, 10f, 3.4f), (3.5f, 10.5f, 2.2f) };
            foreach (var (x, y, r) in puffs) p.Circle(x, y, r + 0.9f, edge);
            foreach (var (x, y, r) in puffs) p.Circle(x, y, r, white);
            foreach (var (x, y, r) in puffs) p.Circle(x + r * 0.3f, y - r * 0.35f, r * 0.5f, shade);
        });
    }

    /// <summary>A big soft puff of steam (semi-transparent white).</summary>
    private static Sprite SteamCloud()
    {
        return Make(32, 20, 16, p =>
        {
            var a = C(255, 255, 255, 120); var b = C(255, 255, 255, 190);
            p.Circle(9f, 9f, 7.5f, a); p.Circle(18f, 11f, 8.5f, a); p.Circle(25f, 8f, 6.5f, a);
            p.Circle(10f, 9f, 5f, b); p.Circle(18f, 11f, 6f, b); p.Circle(24f, 8f, 4f, b);
        });
    }

    /// <summary>A round floor drain: a metal ring with a dark slotted grate, seen from above.</summary>
    private static Sprite FloorDrain()
    {
        return Make(16, 16, 16, p =>
        {
            var rim = C(120, 126, 134); var rimHi = C(176, 182, 190); var hole = C(38, 42, 48); var bar = C(104, 110, 118);
            p.Circle(7.5f, 7.5f, 7.4f, C(70, 74, 80));   // outline
            p.Circle(7.5f, 7.5f, 6.6f, rim);
            p.Circle(7.2f, 7.9f, 5.9f, rimHi);           // light from the top left
            p.Circle(7.5f, 7.5f, 5.2f, rim);
            p.Circle(7.5f, 7.5f, 4.5f, hole);
            // round grate: a ring of slots around a little hub
            p.Circle(7.5f, 7.5f, 3.2f, bar);
            p.Circle(7.5f, 7.5f, 2.4f, hole);
            p.Circle(7.5f, 7.5f, 1.2f, bar);
            p.HLine(3, 12, 7, bar); p.VLine(7, 3, 12, bar);
        });
    }

    /// <summary>A clump of soap bubbles on the floor: white with a pale blue shade at the bottom right and a shine.</summary>
    private static Sprite FoamBlob(bool alt)
    {
        return Make(14, 10, 16, p =>
        {
            var edge = C(150, 185, 215); var white = C(250, 252, 255); var shade = C(205, 225, 242);
            var bubbles = alt
                ? new[] { (4f, 4.5f, 3.4f), (9.5f, 4f, 3.2f), (7f, 6.5f, 2.6f) }
                : new[] { (3.5f, 4f, 3f), (7.5f, 5.5f, 3.8f), (11f, 3.8f, 2.6f) };
            foreach (var (x, y, r) in bubbles) p.Circle(x, y, r + 0.9f, edge);
            foreach (var (x, y, r) in bubbles) p.Circle(x, y, r, white);
            foreach (var (x, y, r) in bubbles) { p.Circle(x + r * 0.35f, y - r * 0.35f, r * 0.45f, shade); }
            foreach (var (x, y, r) in bubbles) p.Set(Mathf.RoundToInt(x - r * 0.4f), Mathf.RoundToInt(y + r * 0.4f), C(255, 255, 255));
        });
    }

    private static Sprite Mood(Color32 col, bool angry)
    {
        return Make(10, 10, 24, p =>
        {
            p.Circle(5, 5, 4.9f, Outline);
            p.Circle(5, 5, 4.1f, col);
            p.Set(3, 6, Outline); p.Set(6, 6, Outline);
            if (angry) { p.HLine(3, 6, 3, Outline); p.Set(2, 7, Outline); p.Set(7, 7, Outline); }
            else { p.HLine(4, 5, 2, Outline); p.Set(3, 3, Outline); p.Set(6, 3, Outline); }
        });
    }

    /// <summary>Rounded 9-slice sprite for uGUI panels / buttons (tinted by Image.color).</summary>
    private static Sprite UiRound(bool button)
    {
        const int n = 24;
        var p = new Painter(n, n);
        var dark = C(25, 20, 35);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                // rounded corners (radius 5)
                int cx = i < 5 ? 5 : i > n - 6 ? n - 6 : i;
                int cy = j < 5 ? 5 : j > n - 6 ? n - 6 : j;
                float d = Mathf.Sqrt((i - cx) * (i - cx) + (j - cy) * (j - cy));
                if (d > 5.2f) continue;
                if (d > 3.9f || i == 0 || j == 0 || i == n - 1 || j == n - 1) p.Set(i, j, dark);
                else if (button && j < 5) p.Set(i, j, C(170, 170, 170));          // pressed-in bottom = depth
                else if (button && j > n - 7) p.Set(i, j, C(255, 255, 255));      // lit top
                else p.Set(i, j, button ? C(225, 225, 225) : C(255, 255, 255));
            }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(p.Px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 16, 0, SpriteMeshType.FullRect, new Vector4(8, 8, 8, 8));
    }

    private static Sprite FloorFront(int unitsW, int unitsH)
    {
        int w = unitsW * 16, h = unitsH * 16;
        return Make(w, h, 16, p =>
        {
            for (int ty = 0; ty < unitsH; ty++)
                for (int tx = 0; tx < unitsW; tx++)
                {
                    var c = ((tx + ty) % 2 == 0) ? C(196, 150, 110) : C(184, 138, 100);
                    p.Rect(tx * 16, ty * 16, 16, 16, c);
                    p.HLine(tx * 16, tx * 16 + 15, ty * 16, C(160, 118, 84));
                    p.HLine(tx * 16, tx * 16 + 15, ty * 16 + 8, C(172, 128, 92));
                }
        });
    }
}
