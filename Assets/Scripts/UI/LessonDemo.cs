using System;
using UnityEngine;
using UnityEngine.UI;
using static UIDemo;

/// <summary>
/// Tutorial pages that show the rules with little looping scenes and pictures instead of paragraphs:
/// the life of an order, what to do after a mistake, where money comes from and goes, and the day's stars.
/// Each Build fills a page area (1300 x 520, anchored at its top) and runs on unscaled time (the tutorial pauses
/// the game). The numbers come from the balance data, so they never go out of date.
/// </summary>
public class LessonDemo : MonoBehaviour
{
    private float period = 10f;
    private Action<float> tick;
    private float started;

    private static readonly Color Back = new Color32(33, 48, 68, 255);
    private static readonly Color Floor = new Color32(52, 70, 92, 255);
    private static readonly Color Tile = new Color32(38, 55, 77, 255);
    private static readonly Color TileNow = new Color32(70, 120, 150, 255);
    private static readonly Color Good = new Color32(124, 240, 128, 255);
    private static readonly Color Bad = new Color32(255, 122, 112, 255);
    private static readonly Color Gold = new Color32(255, 214, 80, 255);
    private static readonly Color Soft = new Color32(201, 219, 234, 255);

    private static BalanceConfig B => GameData.Balance;

    private void OnEnable() => started = Time.unscaledTime;

    private void Update()
    {
        if (tick != null) tick(Mathf.Repeat(Time.unscaledTime - started, period));
    }

    private static Vector2 Mid => new Vector2(0.5f, 0.5f);

    private static RectTransform Area(RectTransform root) =>
        UIFactory.Rect(root, "Lesson", Mid, Mid, Mid, Vector2.zero, new Vector2(1300f, 520f));

    /// <summary>A dark stage with a floor, clipped (the scenes walk in and out of it).</summary>
    private static RectTransform Stage(RectTransform parent, Vector2 pos, Vector2 size)
    {
        var bg = UIFactory.Round(UIFactory.Panel(parent, "Stage", Back, Mid, Mid, Mid, pos, size));
        bg.gameObject.AddComponent<RectMask2D>();
        UIFactory.Panel(bg.transform, "Floor", Floor, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, size.y * 0.32f));
        return bg.rectTransform;
    }

    private static void Walk(Graphic g, Vector2 p, float t) => At(g, p + new Vector2(0f, Mathf.Abs(Mathf.Sin(t * 14f)) * 4f));

    private static void Face(Graphic g, bool right)
    {
        var k = g.rectTransform.localScale;
        g.rectTransform.localScale = new Vector3(Mathf.Abs(k.x) * (right ? 1f : -1f), k.y, 1f);
    }

    /// <summary>A bar that fills from the left (its fill is returned; set fill.rectTransform.sizeDelta.x).</summary>
    private static Image Bar(RectTransform parent, Vector2 pos, Vector2 size, Color fill)
    {
        var bg = Box(parent, new Color(0f, 0f, 0f, 0.35f), pos, size, "Bar");
        var f = Box(bg.rectTransform, fill, new Vector2(-size.x * 0.5f, 0f), size, "Fill");
        f.rectTransform.pivot = new Vector2(0f, 0.5f);
        return f;
    }

    private static Image StarIcon(RectTransform parent, Vector2 pos, float size, bool lit)
    {
        var s = Pic(parent, "star_big", pos, size);
        s.color = lit ? Color.white : new Color(0.3f, 0.3f, 0.4f, 0.8f);
        return s;
    }

    // =====================================================================================
    // 1. The life of an order: bell, take it, the customer leaves (their clock runs), do the steps,
    //    pack, Pickup counter, they come back and pay.
    // =====================================================================================

    public static void BuildOrder(RectTransform root)
    {
        var area = Area(root);
        var d = area.gameObject.AddComponent<LessonDemo>();
        d.period = 10.5f;
        var stage = Stage(area, new Vector2(0f, 120f), new Vector2(1240f, 270f));
        float g = -135f + 270f * 0.32f; // feet line

        // the places, left to right
        float xDrop = -470f, xWash = -150f, xDry = 40f, xPack = 230f, xPick = 450f;
        Pic(stage, "counter_h", new Vector2(xDrop, g + 4f), 150f);
        Pic(stage, ProcessStepUtil.StationArt(ProcessStep.MachineWash), new Vector2(xWash, g + 40f), 86f);
        Pic(stage, ProcessStepUtil.StationArt(ProcessStep.MachineDry), new Vector2(xDry, g + 40f), 86f);
        Pic(stage, ProcessStepUtil.StationArt(ProcessStep.Fold), new Vector2(xPack, g + 34f), 96f);
        Pic(stage, "counter_pickup", new Vector2(xPick, g + 4f), 150f);

        // the middle steps are one example: every kind of cloth has its own (its page shows them)
        var eg = UIFactory.Round(UIFactory.Panel(stage, "Example", new Color(1f, 1f, 1f, 0.06f), Mid, Mid, Mid, new Vector2((xWash + xDry) * 0.5f, g + 52f), new Vector2(xDry - xWash + 150f, 150f)));
        eg.raycastTarget = false;
        Words(stage, "<b>e.g. T-shirt</b>", new Vector2((xWash + xDry) * 0.5f, g + 112f), 22, Gold, 300f);
        var customer = Pic(stage, "customer", new Vector2(-700f, g + 40f), 72f);
        var player = Pic(stage, "player", new Vector2(xDrop + 70f, g + 40f), 72f);
        var cloth = Pic(stage, PixelArt.ClothKey(ClothType.TShirt, 1), new Vector2(xDrop, g + 80f), 40f);
        var bag = Pic(stage, "bag_done", new Vector2(xPack, g + 80f), 44f);
        var ticket = Pic(stage, "order_card", new Vector2(xDrop - 40f, g + 120f), 52f);
        // their patience in line: take the order before it runs out, or they give up and leave
        var patience = Bar(stage, new Vector2(xDrop - 90f, g + 100f), new Vector2(70f, 10f), Good);
        var pay = Words(stage, $"<b>+${ClothPrice(ClothType.TShirt)}</b>", new Vector2(xPick, g + 150f), 34, Good, 200f);

        // the customer's clock: runs from when they leave until they are back
        var clockIcon = Pic(stage, "customer", new Vector2(-560f, 112f), 30f);
        var clock = Bar(stage, new Vector2(-300f, 112f), new Vector2(460f, 14f), Gold);
        float clockW = 460f;

        // the steps along the bottom; the current one lights up
        string[] icons = { "order_card", "customer", ProcessStepUtil.StationArt(ProcessStep.MachineWash), "bag_done", "counter_pickup", "coin" };
        string[] lines =
        {
            "Bell! Press <b>E</b> at Drop-off before their patience runs out",
            "The customer leaves. Be done before they come back",
            "Do its own steps  <color=#FFD650>(e.g. T-shirt: Washer → Dryer)</color>",
            "Fold and bag it at Pack",
            "Put the bag on the Pickup counter",
            "They come back, take it and pay",
        };
        var tiles = new Image[icons.Length];
        float tw = 96f, tg = 44f, x0 = -(icons.Length - 1) * (tw + tg) * 0.5f;
        for (int i = 0; i < icons.Length; i++)
        {
            var p = new Vector2(x0 + i * (tw + tg), -110f);
            tiles[i] = UIFactory.Round(UIFactory.Panel(area, "Step", Tile, Mid, Mid, Mid, p, new Vector2(tw, tw)));
            var tt = (RectTransform)tiles[i].transform;
            if (icons[i] == "coin") Words(tt, "<b>$</b>", Vector2.zero, 52, Gold, 80f);
            else Pic(tt, icons[i], Vector2.zero, tw * 0.7f);
            Words(tt, (i + 1).ToString(), new Vector2(-tw * 0.36f, tw * 0.36f), 20, Soft, 30f);
            if (i == 2) Words(tt, "e.g.", new Vector2(0f, -tw * 0.62f), 20, Gold, 80f);
            if (i > 0)
            {
                var a = Box(area, new Color(0.7f, 0.75f, 0.85f), p - new Vector2((tw + tg) * 0.5f, 0f), new Vector2(16f, 16f), "Arrow");
                a.sprite = ArrowSprite();
            }
        }
        var line = Words(area, "", new Vector2(0f, -200f), 30, Color.white, 1200f);

        d.tick = t =>
        {
            // customer: comes in, orders, leaves; comes back to Pickup at the end
            int step;
            if (t < 1.3f) { Walk(customer, new Vector2(Mathf.Lerp(-700f, xDrop - 90f, Smooth(t / 1.3f)), g + 40f), t); Face(customer, true); }
            else if (t < 2.2f) At(customer, new Vector2(xDrop - 90f, g + 40f));
            else if (t < 3.2f) { Walk(customer, new Vector2(Mathf.Lerp(xDrop - 90f, -700f, Smooth(Phase(t, 2.2f, 3.2f))), g + 40f), t); Face(customer, false); }
            else if (t < 8.0f) At(customer, new Vector2(-700f, g + 40f));
            else if (t < 9.0f) { Walk(customer, new Vector2(Mathf.Lerp(700f, xPick + 90f, Smooth(Phase(t, 8.0f, 9.0f))), g + 40f), t); Face(customer, false); }
            else { At(customer, new Vector2(xPick + 90f, g + 40f)); Face(customer, t < 9.8f ? false : true); }

            ticket.enabled = t > 1.9f && t < 2.7f;
            Scale(ticket, 1f + 0.25f * Hop(Phase(t, 1.9f, 2.2f)));
            float wait = Phase(t, 1.3f, 1.9f);
            patience.transform.parent.gameObject.SetActive(t > 1.3f && t < 1.95f);
            patience.rectTransform.sizeDelta = new Vector2(70f * (1f - wait * 0.6f), 10f);
            patience.color = Color.Lerp(Good, Gold, wait);

            // the clock: full when they leave, running down until they are back
            bool running = t >= 2.2f && t < 9.0f;
            clock.enabled = clockIcon.enabled = t >= 2.2f;
            float left = t < 2.2f ? 1f : Mathf.Lerp(1f, 0.25f, Phase(t, 2.2f, 9.0f));
            clock.rectTransform.sizeDelta = new Vector2(clockW * left, 14f);
            clock.color = running ? Gold : Good;

            // the player carries the cloth along its steps
            float px; bool carry = true; bool bagged = false;
            if (t < 2.6f) { px = xDrop + 70f; carry = t > 2.0f; }
            else if (t < 3.4f) px = Mathf.Lerp(xDrop + 70f, xWash - 60f, Smooth(Phase(t, 2.6f, 3.4f)));
            else if (t < 4.2f) px = xWash - 60f;
            else if (t < 4.8f) px = Mathf.Lerp(xWash - 60f, xDry - 60f, Smooth(Phase(t, 4.2f, 4.8f)));
            else if (t < 5.5f) px = xDry - 60f;
            else if (t < 6.1f) px = Mathf.Lerp(xDry - 60f, xPack - 60f, Smooth(Phase(t, 5.5f, 6.1f)));
            else if (t < 6.8f) { px = xPack - 60f; bagged = t > 6.4f; }
            else if (t < 7.6f) { px = Mathf.Lerp(xPack - 60f, xPick - 60f, Smooth(Phase(t, 6.8f, 7.6f))); bagged = true; }
            else { px = xPick - 60f; bagged = true; carry = false; }
            bool moving = (t > 2.6f && t < 3.4f) || (t > 4.2f && t < 4.8f) || (t > 5.5f && t < 6.1f) || (t > 6.8f && t < 7.6f);
            if (moving) Walk(player, new Vector2(px, g + 40f), t); else At(player, new Vector2(px, g + 40f));
            Face(player, true);
            // in a machine: the cloth sits in it for a moment
            bool inMachine = (t > 3.4f && t < 4.1f) || (t > 4.8f && t < 5.4f);
            Vector2 held = new Vector2(px + 26f, g + 64f);
            cloth.enabled = !bagged && (carry || t < 2.0f) && t > 1.9f;
            if (inMachine) At(cloth, new Vector2(t < 4.2f ? xWash : xDry, g + 40f + Mathf.Sin(t * 30f) * 2f));
            else if (t < 2.0f) At(cloth, new Vector2(xDrop, g + 70f));
            else At(cloth, held);
            // the bag: in the hands, then on the counter until the customer takes it
            bag.enabled = bagged && t < 9.4f;
            At(bag, carry ? held : new Vector2(xPick, g + 66f));

            pay.enabled = t > 9.2f;
            At(pay, new Vector2(xPick, g + 150f + Phase(t, 9.2f, 10.5f) * 30f));

            step = t < 2.2f ? 0 : t < 2.6f ? 1 : t < 6.1f ? 2 : t < 6.8f ? 3 : t < 9.0f ? 4 : 5;
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].color = i == step ? TileNow : Tile;
                float k = i == step ? 1.08f : 1f;
                tiles[i].rectTransform.localScale = new Vector3(k, k, 1f);
            }
            line.text = lines[step];
        };
    }

    // =====================================================================================
    // 1b. An order of 2-3 clothes: each does its own steps; packed, they wait for each other on the Bag Hooks
    //     in one bag; when all are in it is READY and goes to Pickup in one trip, with a bonus.
    // =====================================================================================

    public static void BuildMulti(RectTransform root)
    {
        var area = Area(root);
        var d = area.gameObject.AddComponent<LessonDemo>();
        d.period = 7f;
        var stage = Stage(area, new Vector2(0f, 120f), new Vector2(1240f, 270f));
        float g = -135f + 270f * 0.32f;

        float xIn = -560f, xPack = -300f, xHooks = 40f, xPick = 400f;
        Pic(stage, ProcessStepUtil.StationArt(ProcessStep.Fold), new Vector2(xPack, g + 34f), 96f);
        Pic(stage, "bag_rack", new Vector2(xHooks, g + 50f), 120f);
        Pic(stage, "counter_pickup", new Vector2(xPick, g + 4f), 150f);
        var a = Pic(stage, PixelArt.ClothKey(ClothType.Shirt, 1), new Vector2(xIn, g + 60f), 54f);
        var b = Pic(stage, PixelArt.ClothKey(ClothType.Sweater, 3), new Vector2(xIn, g + 60f), 54f);
        var bag = Pic(stage, "bag_done", new Vector2(xHooks, g + 60f), 56f);
        // over the hook: a dot per cloth, filled when it is in
        var dots = new Image[2];
        for (int i = 0; i < 2; i++)
            dots[i] = UIFactory.Round(Box(stage, Color.white, new Vector2(xHooks - 14f + i * 28f, g + 128f), new Vector2(20f, 20f), "Dot"), "ui_button");
        var ready = Words(stage, "<b>READY</b>", new Vector2(xHooks, g + 160f), 26, Good, 200f);
        int price = Mathf.RoundToInt((ClothPrice(ClothType.Shirt) + ClothPrice(ClothType.Sweater)) * (1f + B.twoClothBonus));
        var pay = Words(stage, $"<b>+${price}</b>  <color=#FFD650>+{Pct(B.twoClothBonus)}</color>", new Vector2(xPick, g + 150f), 32, Good, 320f);
        var line = Words(area, "", new Vector2(0f, -40f), 30, Color.white, 1200f);

        Vector2 Hopping(float t, float from, float to, float t0, float t1, float h)
        {
            float k = Phase(t, t0, t1);
            return new Vector2(Mathf.Lerp(from, to, Smooth(k)), g + 60f + Hop(k) * h);
        }

        d.tick = t =>
        {
            // first cloth: Pack, then onto a hook in a bag; second: Pack, then into the same bag
            a.enabled = t < 1.5f;
            At(a, t < 0.8f ? Hopping(t, xIn, xPack, 0f, 0.8f, 50f) : new Vector2(xPack, g + 60f + Mathf.Sin(t * 30f) * 2f));
            b.enabled = t > 1.6f && t < 3.4f;
            At(b, t < 2.4f ? Hopping(t, xIn, xPack, 1.6f, 2.4f, 50f) : new Vector2(xPack, g + 60f + Mathf.Sin(t * 30f) * 2f));

            bag.enabled = t > 1.5f && t < 5.6f;
            if (t < 2.0f) At(bag, Hopping(t, xPack, xHooks, 1.5f, 2.0f, 60f));
            else if (t < 4.4f) At(bag, new Vector2(xHooks, g + 60f));
            else At(bag, Hopping(t, xHooks, xPick, 4.4f, 5.1f, 60f));
            if (t > 3.4f && t < 3.8f) Scale(bag, 1f + 0.2f * Hop(Phase(t, 3.4f, 3.8f))); else Scale(bag, 1f);

            int inBag = t > 3.4f ? 2 : t > 2.0f ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                dots[i].gameObject.SetActive(t > 2.0f && t < 4.4f);
                dots[i].color = i < inBag ? Good : new Color(0.3f, 0.32f, 0.42f);
            }
            ready.enabled = t > 3.5f && t < 4.4f;
            pay.enabled = t > 5.3f;
            At(pay, new Vector2(xPick, g + 150f + Phase(t, 5.3f, 7f) * 24f));

            line.text = t < 2.0f ? "Each cloth does its own steps, then Pack"
                      : t < 3.4f ? "Its bag waits on the <b>Bag Hooks</b>"
                      : t < 4.4f ? "The next ones go into the same bag"
                      : "All in: <color=#7CF080>READY</color>. One trip to Pickup";
        };

        // the bonus, and what happens when one is not done
        var good = UIFactory.Round(UIFactory.Panel(area, "All done", Tile, Mid, Mid, Mid, new Vector2(-322f, -160f), new Vector2(600f, 130f)));
        var gt = (RectTransform)good.transform;
        Pic(gt, "bag_done", new Vector2(-230f, 0f), 76f);
        Words(gt, "<b>All done</b>", new Vector2(40f, 30f), 28, Good, 460f);
        Words(gt, $"2 clothes <b>+{Pct(B.twoClothBonus)}</b>   3 clothes <b>+{Pct(B.threeClothBonus)}</b>", new Vector2(40f, -18f), 24, Color.white, 460f);
        var bad = UIFactory.Round(UIFactory.Panel(area, "Not all", Tile, Mid, Mid, Mid, new Vector2(322f, -160f), new Vector2(600f, 130f)));
        var bt = (RectTransform)bad.transform;
        Pic(bt, "bag_unfinished", new Vector2(-230f, 0f), 76f);
        Words(bt, "<b>One not done</b>", new Vector2(40f, 30f), 28, Gold, 460f);
        Words(bt, "No bonus, no tip, refund for that one", new Vector2(40f, -18f), 24, Color.white, 460f);
        UIPopIn.On(good, 0f);
        UIPopIn.On(bad, 0.1f);
    }

    private static int ClothPrice(ClothType type)
    {
        var data = GameData.Cloth(type);
        return data != null ? data.profit : 60;
    }

    // =====================================================================================
    // 2. A mistake: wrong machine -> a star falls off and it gets a defect -> Fix Bench -> back to its step.
    //    At 0 stars it is ruined. Then the three bags it can go home in.
    // =====================================================================================

    public static void BuildMistakes(RectTransform root)
    {
        var area = Area(root);
        var d = area.gameObject.AddComponent<LessonDemo>();
        d.period = 6.6f;
        var stage = Stage(area, new Vector2(0f, 128f), new Vector2(1240f, 250f));
        float g = -125f + 250f * 0.32f;

        float xStart = -480f, xWrong = -200f, xFix = 120f, xNext = 420f;
        var wrong = Pic(stage, ProcessStepUtil.StationArt(ProcessStep.MachineDry), new Vector2(xWrong, g + 40f), 86f);
        Pic(stage, "fixbench", new Vector2(xFix, g + 36f), 100f);
        var next = Pic(stage, ProcessStepUtil.StationArt(ProcessStep.AirDry), new Vector2(xNext, g + 40f), 96f);
        var cross = Words(stage, "<b>✕</b>", new Vector2(xWrong + 34f, g + 76f), 54, Bad, 60f);
        var check = Words(stage, "<b>✓</b>", new Vector2(xNext + 40f, g + 84f), 50, Good, 60f);
        var fixBar = Bar(stage, new Vector2(xFix, g - 30f), new Vector2(110f, 12f), Good);

        var cloth = Pic(stage, PixelArt.ClothKey(ClothType.Shirt, 0), new Vector2(xStart, g + 60f), 70f);
        var stain = Pic(stage, "stain", new Vector2(xStart, g + 56f), 34f);
        var stars = new Image[3];
        for (int i = 0; i < 3; i++) stars[i] = StarIcon(stage, Vector2.zero, 26f, true);

        var line = Words(area, "", new Vector2(0f, -22f), 30, Color.white, 1200f);

        d.tick = t =>
        {
            float x;
            if (t < 0.8f) x = Mathf.Lerp(xStart, xWrong, Smooth(t / 0.8f));
            else if (t < 1.8f) x = xWrong;
            else if (t < 2.8f) x = Mathf.Lerp(xWrong, xFix, Smooth(Phase(t, 1.8f, 2.8f)));
            else if (t < 4.0f) x = xFix;
            else if (t < 5.0f) x = Mathf.Lerp(xFix, xNext, Smooth(Phase(t, 4.0f, 5.0f)));
            else x = xNext;
            bool hopping = (t < 0.8f) || (t > 1.8f && t < 2.8f) || (t > 4.0f && t < 5.0f);
            float hop = hopping ? Hop(t < 0.8f ? t / 0.8f : t < 2.8f ? Phase(t, 1.8f, 2.8f) : Phase(t, 4.0f, 5.0f)) * 50f : 0f;
            var cp = new Vector2(x, g + 60f + hop);
            At(cloth, cp);

            bool hurt = t > 1.0f;
            bool fixedUp = t > 3.9f;
            stain.enabled = hurt && !fixedUp;
            At(stain, cp + new Vector2(4f, -6f));
            cross.enabled = t > 0.9f && t < 1.9f;
            Scale(cross, 1f + 0.4f * Hop(Phase(t, 0.9f, 1.2f)));
            At(wrong, new Vector2(xWrong + (t > 0.8f && t < 1.2f ? Mathf.Sin(t * 70f) * 4f : 0f), g + 40f));
            fixBar.enabled = t > 2.8f && t < 4.2f;
            fixBar.rectTransform.sizeDelta = new Vector2(110f * Phase(t, 2.9f, 3.9f), 12f);
            check.enabled = t > 5.0f;

            // the three stars ride above it; the third falls off at the wrong machine
            for (int i = 0; i < 3; i++)
            {
                var sp = cp + new Vector2((i - 1) * 28f, 58f);
                if (i == 2 && hurt)
                {
                    float f = Phase(t, 1.0f, 1.7f);
                    sp = Vector2.Lerp(sp, sp + new Vector2(30f, -120f), f);
                    stars[i].color = new Color(0.3f, 0.3f, 0.4f, t < 1.7f ? 1f - f * 0.5f : 0.5f);
                    if (t >= 1.7f) sp = cp + new Vector2(28f, 58f); // stays grey on the cloth afterwards
                }
                else stars[i].color = Color.white;
                At(stars[i], sp);
            }

            line.text = t < 1.8f ? "Wrong machine: <color=#FF7A70>-1 ★</color> and a defect"
                      : t < 4.0f ? "Hold <b>E</b> at the <b>Fix Bench</b> to repair it"
                      : "Then carry on from the same step";
        };

        // what it can go home in
        var bags = new[]
        {
            ("bag_done", "Finished", "Full pay", Good),
            ("bag_unfinished", "Not finished", $"No pay, refund {Pct(B.returnCompensation)}", Gold),
            ("bag_ruined", "0 ★ = Ruined", $"No pay, refund {Pct(B.ruinedCompensation)}", Bad),
        };
        Words(area, "Bag it at Pack. Not done? Hold <b>E</b> there to bag it as it is", new Vector2(0f, -76f), 24, Soft, 1200f);
        for (int i = 0; i < bags.Length; i++)
        {
            var (key, name, money, col) = bags[i];
            var tile = UIFactory.Round(UIFactory.Panel(area, name, Tile, Mid, Mid, Mid, new Vector2((i - 1) * 400f, -172f), new Vector2(370f, 130f)));
            var tt = (RectTransform)tile.transform;
            UIPopIn.On(tile, 0.08f * i);
            Pic(tt, key, new Vector2(-120f, 0f), 84f);
            Words(tt, $"<b>{name}</b>", new Vector2(50f, 22f), 28, col, 250f);
            Words(tt, money, new Vector2(50f, -22f), 24, Color.white, 250f);
        }
    }

    private static string Pct(float f) => $"{Mathf.RoundToInt(f * 100f)}%";

    // =====================================================================================
    // 3. Money: what comes in (by the cloth's stars, tips) and what goes out (late, refunds, bags).
    // =====================================================================================

    public static void BuildMoney(RectTransform root)
    {
        var area = Area(root);
        var d = area.gameObject.AddComponent<LessonDemo>();
        d.period = 1f;

        Column(area, -322f, "+", "Money in", Good, out var left);
        Column(area, 322f, "−", "Money out", Bad, out var right);

        // in: the pay for a cloth by its stars left
        float y = 112f;
        for (int s = 3; s >= 1; s--)
        {
            for (int i = 0; i < 3; i++) StarIcon(left, new Vector2(-190f + i * 34f, y), 30f, i < s);
            Words(left, $"<b>{Pct(B.starPayout[s])}</b> of the price", new Vector2(80f, y), 26, Color.white, 300f);
            y -= 52f;
        }
        Pic(left, "customer", new Vector2(-156f, y - 18f), 52f);
        Words(left, "<b>x3</b>", new Vector2(-110f, y - 2f), 22, Gold, 60f);
        Words(left, $"On time in a row: <b>+{Pct(B.tipPerStreak)}</b> tip\neach, up to +{Pct(B.tipPerStreak * B.tipStreakMax)}", new Vector2(80f, y - 18f), 24, Color.white, 320f);

        // out
        y = 112f;
        Row(right, "customer", "deco_clock", $"Back before it's done: pay <b>{Pct(B.lateMultiplier)}</b>", y); y -= 70f;
        Row(right, "customer", "star", $"Kept waiting too long: <b>{Pct(B.furiousMultiplier)}</b>", y, Bad); y -= 70f;
        Row(right, "bag_unfinished", null, $"Not finished: no pay, refund <b>{Pct(B.returnCompensation)}</b>", y); y -= 70f;
        Row(right, "bag_ruined", null, $"Ruined: no pay, refund <b>{Pct(B.ruinedCompensation)}</b>", y); y -= 70f;
        Row(right, "fold", null, $"New pack of bags: <b>-${B.bagPackCost}</b>", y);
    }

    private static void Column(RectTransform area, float x, string sign, string title, Color col, out RectTransform body)
    {
        var panel = UIFactory.Round(UIFactory.Panel(area, title, Tile, Mid, Mid, Mid, new Vector2(x, -20f), new Vector2(620f, 470f)));
        body = (RectTransform)panel.transform;
        UIPopIn.On(panel, x < 0 ? 0f : 0.1f);
        Words(body, $"<b>{sign}  {title}</b>", new Vector2(0f, 192f), 38, col, 560f);
        Box(body, col, new Vector2(0f, 160f), new Vector2(560f, 4f), "Line");
    }

    private static void Row(RectTransform parent, string icon, string badge, string text, float y, Color? badgeTint = null)
    {
        Pic(parent, icon, new Vector2(-230f, y), 52f);
        if (badge != null)
        {
            var b = Pic(parent, badge, new Vector2(-196f, y + 18f), 28f);
            if (badgeTint.HasValue) b.color = badgeTint.Value;
        }
        var t = Words(parent, text, new Vector2(50f, y), 24, Color.white, 470f);
        t.alignment = TextAnchor.MiddleLeft;
    }

    // =====================================================================================
    // 4. The day's stars: today's money fills a bar past the three goals. Not the clothes' stars.
    // =====================================================================================

    public static void BuildDayStars(RectTransform root)
    {
        var area = Area(root);
        var d = area.gameObject.AddComponent<LessonDemo>();
        d.period = 5.5f;
        var day = B.days != null && B.days.Count > 0 ? B.days[0] : null;
        int one = day != null ? day.OneStar : 150, two = day != null ? day.TwoStars : 300, three = day != null ? day.ThreeStars : 450;
        float top = three * 1.15f;

        Words(area, "<b>Day 1</b>: earn money before closing time", new Vector2(0f, 200f), 30, Soft, 1200f);
        const float barW = 1000f;
        var fill = Bar(area, new Vector2(0f, 90f), new Vector2(barW, 40f), Good);
        var money = Words(area, "", new Vector2(-barW * 0.5f, 140f), 34, Gold, 200f);
        int[] goals = { one, two, three };
        var big = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            float gx = -barW * 0.5f + barW * goals[i] / top;
            Box(area, Color.white, new Vector2(gx, 90f), new Vector2(4f, 56f), "Goal");
            for (int s = 0; s <= i; s++) StarIcon(area, new Vector2(gx + (s - i * 0.5f) * 26f, 30f), 24f, true);
            Words(area, $"${goals[i]}", new Vector2(gx, 0f), 26, Color.white, 120f);
            big[i] = StarIcon(area, new Vector2((i - 1) * 110f, -96f), 90f, false);
        }

        // two kinds of stars
        var a = UIFactory.Round(UIFactory.Panel(area, "Clothes", Tile, Mid, Mid, Mid, new Vector2(-330f, -212f), new Vector2(600f, 86f)));
        Pic((RectTransform)a.transform, PixelArt.ClothKey(ClothType.Shirt, 2), new Vector2(-250f, 0f), 56f);
        for (int i = 0; i < 3; i++) StarIcon((RectTransform)a.transform, new Vector2(-196f + i * 24f, 16f), 20f, i < 2);
        Words((RectTransform)a.transform, "Stars on a cloth = how well it's done", new Vector2(50f, 0f), 22, Color.white, 470f);
        var b = UIFactory.Round(UIFactory.Panel(area, "Shop", Tile, Mid, Mid, Mid, new Vector2(330f, -212f), new Vector2(600f, 86f)));
        Pic((RectTransform)b.transform, "assistant", new Vector2(-250f, 0f), 56f);
        Words((RectTransform)b.transform, "Shop and wages don't cost you stars", new Vector2(40f, 0f), 22, Color.white, 470f);

        d.tick = t =>
        {
            float k = Smooth(Phase(t, 0.3f, 4.2f));
            int now = Mathf.RoundToInt(top * 0.98f * k);
            fill.rectTransform.sizeDelta = new Vector2(barW * now / top, 40f);
            money.text = $"<b>${now}</b>";
            At(money, new Vector2(-barW * 0.5f + barW * now / top, 140f));
            for (int i = 0; i < 3; i++)
            {
                bool lit = now >= goals[i];
                big[i].color = lit ? Color.white : new Color(0.3f, 0.3f, 0.4f, 0.8f);
                float since = lit ? (now - goals[i]) / (top * 0.08f) : 0f;
                Scale(big[i], lit && since < 1f ? 1f + 0.3f * Hop(since) : 1f);
            }
        };
    }
}
