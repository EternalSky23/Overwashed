using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One shop day = one level. Each day brings something new (a cloth type, orders of several clothes, random events)
/// and is rated 1 - 3 stars on what the shop earned that day (cash at closing minus cash at opening).
/// The days are in Balance.asset (BalanceConfig.days); see docs/Balancing.md.
/// </summary>
[Serializable]
public class DayConfig
{
    public string title = "Day";
    [Tooltip("What is new today (shown on the day card and when the day starts).")]
    [TextArea] public string intro = "";
    [Tooltip("Shown in the round only (not on the day card): the new random events, one per line.")]
    [TextArea] public string watchOut = "";
    [Tooltip("Seconds from opening to closing time.")]
    public float length = 240f;

    [Header("Clothes (seconds into the day they start coming, -1 = not today)")]
    public float shirtFrom = 0f;
    public float sweaterFrom = -1f;
    public float suitFrom = -1f;

    [Header("Orders of several clothes (-1 = not today)")]
    public float twoClothFrom = -1f;
    public float threeClothFrom = -1f;

    [Header("Random events today")]
    [Tooltip("How many random events the day plan spreads over the day (DayPlan; endless mode: the director).")]
    public int eventCount = 3;
    public bool kids = false;
    public bool kits = true;
    public bool vips = false;
    public bool power = false;   // the breaker may trip (power cut in the workshop)
    public bool focus = false;   // focus time: time stands still for a few seconds (good event)
    public bool foam = false;    // a washer foams over: slippery floor
    public bool overclock = false; // a machine runs 4x faster but shoots the clothes out
    public bool lavender = false;  // reversed controls for a few seconds
    public bool steam = false;     // every cloth is lost in a puff of steam for a few seconds
    public bool clingy = false;    // static cling: clothes stick to the players in a chain
    public bool nano = false;      // nano detergent: wrong steps cost no star for a while (good event)
    public bool basket = false;    // double-deck basket: carry up to 3 clothes for a while (good event)

    [Tooltip("Busier (> 1) or calmer (< 1) than the load curve.")]
    public float loadScale = 1f;

    [Header("Endless mode (no closing time)")]
    [Tooltip("No closing time: the day goes on, busier every wave, until too many strikes.")]
    public bool endless = false;
    [Tooltip("Endless: ruined clothes + customers who gave up in line that close the shop.")]
    public int strikes = 5;
    [Tooltip("Endless: seconds per wave; each wave is busier.")]
    public float waveLength = 45f;
    [Tooltip("Endless: workload of the first wave, added per wave, and the most it gets.")]
    public float startLoad = 0.5f, loadPerWave = 0.06f, maxLoad = 1.4f;

    [Header("Stars: what the shop earns today ($)")]
    public int oneStar = 150;
    public int twoStars = 300;
    public int threeStars = 450;

    /// <summary>Seconds into the day this cloth type starts coming, or -1 when it does not come today.</summary>
    public float From(ClothType t)
    {
        switch (t)
        {
            case ClothType.Shirt: return shirtFrom;
            case ClothType.Sweater: return sweaterFrom;
            case ClothType.Suit: return suitFrom;
            default: return 0f;
        }
    }

    public bool Allows(RandomEventManager.EventKind k)
    {
        switch (k)
        {
            case RandomEventManager.EventKind.Kid: return kids;
            case RandomEventManager.EventKind.Power: return power;
            case RandomEventManager.EventKind.Focus: return focus;
            case RandomEventManager.EventKind.Foam: return foam;
            case RandomEventManager.EventKind.Overclock: return overclock;
            case RandomEventManager.EventKind.Lavender: return lavender;
            case RandomEventManager.EventKind.Steam: return steam;
            case RandomEventManager.EventKind.Static: return clingy;
            case RandomEventManager.EventKind.Nano: return nano;
            case RandomEventManager.EventKind.Basket: return basket;
            case RandomEventManager.EventKind.Kit: return kits;
            case RandomEventManager.EventKind.Vip: return vips;
            default: return true;
        }
    }

    /// <summary>The star goals (no plan: the set ones, two players x1.8, GameData.StarScale).</summary>
    /// Once the day is planned (DayPlan), the goals come from the plan: a share of what the ideal players would earn.
    public int OneStar => Planned(1) ?? Scaled(oneStar);
    public int TwoStars => Planned(2) ?? Scaled(twoStars);
    public int ThreeStars => Planned(3) ?? Scaled(threeStars);
    private int? Planned(int stars) => DayPlan.Current != null && DayPlan.Current.Day == this ? DayPlan.Current.Goal(stars) : (int?)null;
    private static int Scaled(int v) => Mathf.FloorToInt(v * GameData.StarScale / 10f + 0.5f) * 10; // to $10, halves up

    /// <summary>Stars for earning this much today (0 - 3).</summary>
    public int StarsFor(int earned) => earned >= ThreeStars ? 3 : earned >= TwoStars ? 2 : earned >= OneStar ? 1 : 0;

    /// <summary>Money needed for the next star (0 when it has all three).</summary>
    public int NextStarAt(int earned) => earned < OneStar ? OneStar : earned < TwoStars ? TwoStars : earned < ThreeStars ? ThreeStars : 0;

    /// <summary>The endless mode: everything from the start, longer orders after a while, all events.</summary>
    public static DayConfig EndlessDefault() => new DayConfig
    {
        title = "Endless", endless = true, length = 0f,
        intro = "No closing time. Every wave brings more customers.\nThe shop closes after 5 ruined clothes or lost customers.",
        shirtFrom = 0f, sweaterFrom = 0f, suitFrom = 0f, twoClothFrom = 60f, threeClothFrom = 180f,
        kids = true, kits = true, vips = true, power = true, focus = true, foam = true, overclock = true, lavender = true, steam = true, clingy = true, nano = true, basket = true, loadScale = 1f,
    };

    private readonly List<BalanceConfig.LoadPhase> waves = new List<BalanceConfig.LoadPhase>();

    /// <summary>Endless: the wave at this time (1, 2, 3 ...), its workload rising each wave.</summary>
    public BalanceConfig.LoadPhase WaveAt(float elapsed)
    {
        int n = Mathf.Max(0, Mathf.FloorToInt(elapsed / Mathf.Max(5f, waveLength)));
        while (waves.Count <= n)
        {
            int i = waves.Count;
            float load = Mathf.Min(maxLoad, startLoad + i * loadPerWave);
            // every third wave is a rush (announced with a banner), a little busier still
            bool rush = i > 0 && i % 3 == 2;
            waves.Add(new BalanceConfig.LoadPhase { name = rush ? $"Wave {i + 1} rush" : $"Wave {i + 1}", from = i * waveLength, load = Mathf.Min(maxLoad, load + (rush ? 0.1f : 0f)) });
        }
        return waves[n];
    }

    public static List<DayConfig> Defaults() => new List<DayConfig>
    {
        new DayConfig
        {
            title = "Grand Opening", intro = "T-shirts and shirts.",
            shirtFrom = 45f, kits = true, loadScale = 0.8f, eventCount = 1,
            oneStar = 150, twoStars = 300, threeStars = 450,
        },
        new DayConfig
        {
            title = "Sweater Weather", intro = "New: sweaters.\nWatch out for kids!",
            watchOut = "An overclocked machine shoots clothes out: catch them at its door!\nNano detergent: for a while, wrong steps cost no star!",
            shirtFrom = 0f, sweaterFrom = 30f, twoClothFrom = 100f, kids = true, kits = true, focus = true, overclock = true, nano = true, loadScale = 0.9f, eventCount = 3,
            oneStar = 200, twoStars = 400, threeStars = 600,
        },
        new DayConfig
        {
            title = "Suit Up", intro = "New: suits\nand VIPs.",
            watchOut = "A washer may foam over - the floor gets slippery!\nA lavender scent may flip your controls!",
            shirtFrom = 0f, sweaterFrom = 0f, suitFrom = 40f, twoClothFrom = 60f,
            kids = true, kits = true, vips = true, focus = true, foam = true, overclock = true, lavender = true, nano = true, loadScale = 1f, eventCount = 4,
            oneStar = 250, twoStars = 500, threeStars = 750,
        },
        new DayConfig
        {
            title = "Big Bags", intro = "Up to 3 clothes\na customer.",
            watchOut = "The wiring may trip: the workshop goes dark - switch the power back on at the breaker box.\nSteam may hide the clothes: remember which is which!\nDouble-deck basket: carry up to 3 clothes for a while!",
            shirtFrom = 0f, sweaterFrom = 0f, suitFrom = 0f, twoClothFrom = 30f, threeClothFrom = 110f,
            kids = true, kits = true, vips = true, power = true, focus = true, foam = true, overclock = true, lavender = true, steam = true, nano = true, basket = true, loadScale = 1.05f, eventCount = 5,
            oneStar = 300, twoStars = 600, threeStars = 900,
        },
        new DayConfig
        {
            title = "Rush Day", intro = "Everything!",
            watchOut = "Static: clothes stick to you - Space at a station puts the first one in!",
            shirtFrom = 0f, sweaterFrom = 0f, suitFrom = 0f, twoClothFrom = 0f, threeClothFrom = 50f,
            kids = true, kits = true, vips = true, power = true, focus = true, foam = true, overclock = true, lavender = true, steam = true, clingy = true, nano = true, basket = true, loadScale = 1.15f, eventCount = 6,
            oneStar = 350, twoStars = 700, threeStars = 1050,
        },
    };
}

/// <summary>Best stars per day, kept between sessions (PlayerPrefs). A day opens when the day before has a star.</summary>
public static class DayProgress
{
    /// <summary>Tests use their own keys so they never touch the player's progress.</summary>
    public static string KeyPrefix = "overwashed_day";

    /// <summary>Best money earned on a day (the endless mode is day DayCount), kept apart for 1 and 2 players.</summary>
    public static int BestMoney(int day) => PlayerPrefs.GetInt(BestKey(day, "money"), 0);
    /// <summary>Endless: the longest the shop stayed open (seconds).</summary>
    public static float BestTime(int day) => PlayerPrefs.GetFloat(BestKey(day, "time"), 0f);
    private static string BestKey(int day, string what) => $"{KeyPrefix}{day}_best_{what}{(GameData.Players > 1 ? "_2p" : "")}";
    public static bool HasBest(int day) => PlayerPrefs.HasKey(BestKey(day, "money"));

    /// <summary>Who holds the record of a day ("" if nobody gave a name).</summary>
    public static string BestName(int day) => PlayerPrefs.GetString(BestKey(day, "name"), "");
    public static void SetBestName(int day, string name) { PlayerPrefs.SetString(BestKey(day, "name"), name ?? ""); PlayerPrefs.Save(); }
    /// <summary>The last RecordBest set a record (money or, endless, time) - the first result of a day included.</summary>
    public static bool JustSetBest { get; private set; }

    /// <summary>Keep the most money earned (and, endless, the longest time). True when the money is a new best.</summary>
    public static bool RecordBest(int day, int money, float time = 0f)
    {
        bool had = HasBest(day);
        bool best = !had || money > BestMoney(day);
        bool longer = time > BestTime(day);
        if (best) PlayerPrefs.SetInt(BestKey(day, "money"), money);
        if (longer) PlayerPrefs.SetFloat(BestKey(day, "time"), time);
        // a new record (the first one too): whose it is gets asked on the result screen
        JustSetBest = (best && money > 0) || longer;
        if (JustSetBest) PlayerPrefs.DeleteKey(BestKey(day, "name"));
        PlayerPrefs.Save();
        return best && had; // the very first result is not a "new best"
    }

    /// <summary>Every day (and the endless mode) can be picked from the start: play any day in any order.
    /// Set to false to go back to "a star on a day opens the next one".</summary>
    public const bool AllOpen = true;

    /// <summary>The endless mode (open from the start, or with a star on the last day when AllOpen is off).</summary>
    public static bool EndlessUnlocked(int dayCount) => AllOpen || (dayCount > 0 && Stars(dayCount - 1) >= 1);

    public static int Stars(int day) => PlayerPrefs.GetInt($"{KeyPrefix}{day}_stars", 0);

    public static bool IsUnlocked(int day) => AllOpen || day <= 0 || Stars(day - 1) >= 1;

    /// <summary>Keep the best result. True when it is a new best.</summary>
    public static bool Record(int day, int stars)
    {
        if (stars <= Stars(day)) return false;
        PlayerPrefs.SetInt($"{KeyPrefix}{day}_stars", stars);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>The first open day without 3 stars (or the last open one): what Start plays.</summary>
    public static int Suggested(int count)
    {
        int last = 0;
        for (int i = 0; i < count; i++)
        {
            if (!IsUnlocked(i)) break;
            last = i;
            if (Stars(i) < 3) return i;
        }
        return last;
    }

    public static void ResetAll(int count)
    {
        for (int i = 0; i <= count; i++)
        {
            PlayerPrefs.DeleteKey($"{KeyPrefix}{i}_stars");
            foreach (var w in new[] { "money", "time", "name" })
                foreach (var pl in new[] { "", "_2p" }) PlayerPrefs.DeleteKey($"{KeyPrefix}{i}_best_{w}{pl}");
        }
        PlayerPrefs.Save();
    }
}
