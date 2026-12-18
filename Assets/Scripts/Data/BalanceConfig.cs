using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every tunable number of a round in one place (Assets/Resources/Data/Balance.asset).
/// The PacingModel turns these numbers into expected handling times, and the OrderDirector
/// uses those times to decide WHEN the next order / event comes and HOW LONG a customer waits.
/// See docs/Balancing.md.
/// </summary>
[CreateAssetMenu(fileName = "Balance", menuName = "Overwashed/Balance Config")]
public class BalanceConfig : ScriptableObject
{
    [Header("Days (one day = one level, 1 - 3 stars)")]
    public List<DayConfig> days = DayConfig.Defaults();
    [Tooltip("The endless mode (opens with a star on the last day).")]
    public DayConfig endless = DayConfig.EndlessDefault();

    [Header("Round")]
    [Tooltip("Free play (tests, screenshots): the length of a round with everything in it. A day uses its own length.")]
    public float roundLength = 600f;
    [Tooltip("The round is one shop day: the clocks run from opening to closing time over roundLength.")]
    public float openHour = 9f;
    public float closeHour = 18f;
    public int startingCash = 250; // one shop buy at opening; more with the day's earnings

    [Header("Machine times (passive, seconds)")]
    public float washerTime = 8f;
    public float dryerTime = 8f;
    public float dryCleanTime = 10f;
    public float airDryTime = 10f;
    [Tooltip("A finished machine adds a defect every N seconds until it is emptied.")]
    public float machineOverdue = 20f;
    [Tooltip("The last N seconds before a finished machine's overdue hit: it flashes orange, beeps and counts down.")]
    public float machineWarnTime = 8f;

    [Header("Overdue machines get worse (seconds since the machine finished)")]
    [Tooltip("Second hit: a washer's cloth gets more mold (-1 star), a dryer / dry cleaner catches fire (the cloth is ruined). " +
             "The first hit is machineOverdue: moldy in a washer, overheated (smoking) in a dryer (-1 star).")]
    public float overdueSecondHit = 35f;
    [Tooltip("A dryer / dry cleaner that was smoking keeps smoking this many seconds after its cloth is taken out " +
             "(nothing can go in meanwhile), then it has cooled down by itself.")]
    public float smokeCoolTime = 8f;
    [Tooltip("A fire spreads to the nearest machine / table within fireSpreadRange every N seconds.")]
    public float fireSpreadEvery = 10f;
    public float fireSpreadRange = 2.4f;
    [Tooltip("At most this many stations burn at once.")]
    public int fireMaxSpots = 3;
    [Tooltip("Seconds of spraying (hold E with the extinguisher) to put out one fire.")]
    public float extinguishTime = 1.5f;
    [Tooltip("A station that was on fire can not be used for N seconds after it is put out.")]
    public float fireCoolTime = 5f;

    [Header("Hand work (active, seconds)")]
    public float stainRemoveTime = 2f;
    public float foldTime = 0.8f;
    public float repairTime = 3f;
    [Tooltip("Hand wash: progress added per E press (10 presses = done).")]
    public float scrubPerPress = 0.1f;
    [Tooltip("Assumed mash speed of a player (presses per second) for the pacing model.")]
    public float assumedPressesPerSecond = 6f;
    public float ironFillTime = 2.2f;
    public float ironZoneMin = 0.62f;
    public float ironZoneMax = 0.85f;

    [Header("Player model")]
    public float playerSpeed = 5.2f;
    [Tooltip("Real paths are longer than straight lines (furniture, turning).")]
    public float pathFactor = 1.35f;
    [Tooltip("Seconds per pick up / put down.")]
    public float handleTime = 0.35f;
    [Tooltip("Seconds lost to the fade when walking through the door between rooms.")]
    public float doorTime = 0.6f;

    [Header("Orders")]
    public int maxActiveOrders = 4;
    [Tooltip("Pickup time (customer comes back) = lead time x this factor + queue buffer.")]
    public float patienceFactor = 1.7f;
    public float patienceBuffer = 20f;
    [Tooltip("Unused since customers come back for their clothes (see pickupWait).")]
    public float lateGraceFraction = 0.5f;
    [Range(0f, 1f)] public float lateMultiplier = 0.5f;
    public float minSpawnGap = 6f;
    [Tooltip("Seconds a customer waits in line for the player to take the order before leaving.")]
    public float queuePatience = 25f;
    [Tooltip("Seconds a returning customer waits patiently when the cloth is not ready (late). After that they are " +
             "furious but still wait for their clothes (nobody leaves without them).")]
    public float pickupWait = 18f;
    [Range(0f, 1f), Tooltip("Pay for a cloth handed over after the customer got furious.")]
    public float furiousMultiplier = 0.25f;

    [Header("Bags (the Pack station uses one per order)")]
    [Tooltip("Bags the Pack station holds; opening a new pack fills it up to this.")]
    public int bagMax = 6;
    [Tooltip("At or below this many bags the counter turns yellow, and a new pack can be opened (hold E at Pack).")]
    public int bagLowWarn = 2;
    [Tooltip("What a new pack of bags costs.")]
    public int bagPackCost = 8;
    [Tooltip("Seconds of holding E to open a new pack.")]
    public float bagRefillTime = 1.5f;

    [Header("Orders of several clothes (packed into one bag on the Bag Hooks)")]
    [Tooltip("From this many seconds into the day a customer may bring 2 clothes.")]
    public float twoClothAfter = 90f;
    [Range(0f, 1f)] public float twoClothChance = 0.35f;
    [Tooltip("From this many seconds into the day a customer may bring 3 clothes.")]
    public float threeClothAfter = 210f;
    [Range(0f, 1f)] public float threeClothChance = 0.2f;
    [Tooltip("Extra pay when every cloth of an order of 2 / 3 comes back done.")]
    public float twoClothBonus = 0.1f;
    public float threeClothBonus = 0.2f;
    [Tooltip("An order of several clothes waits this much longer per cloth after the first (one late cloth makes " +
             "the whole order late, and there is the Bag Hooks to manage).")]
    public float multiClothPatience = 0.1f;

    [Header("On-time streak tips")]
    [Tooltip("Each on-time delivery in a row adds this much tip (0.1 = +10% of the pay). A late delivery, a return or a " +
             "ruined cloth resets the streak.")]
    public float tipPerStreak = 0.1f;
    [Tooltip("The tip stops growing after this many on-time deliveries in a row (5 x 10% = +50%).")]
    public int tipStreakMax = 5;

    [Header("Returns (nothing is thrown away: every cloth goes back to its customer)")]
    [Tooltip("Handing a cloth back unfinished: the customer is refunded this x the cloth's compensation.")]
    public float returnCompensation = 0.5f;
    [Tooltip("Handing a ruined cloth back: the customer is paid this x the cloth's compensation.")]
    public float ruinedCompensation = 1.5f;
    [Tooltip("Pack station: seconds of E to bag a ruined / unfinished cloth for return (no folding). A finished one is folded (foldTime) and then bagged (this).")]
    public float returnBagTime = 0.5f;
    [Tooltip("A cloth delivered early: its customer comes back within this many seconds.")]
    public float readyNotice = 8f;
    [Tooltip("The first customer in line rings the counter bell again every N seconds.")]
    public float bellRepeat = 8f;
    [Tooltip("At most this many customers queue at the counter (the director waits).")]
    public int maxLine = 6;
    [Tooltip("How many seconds of player work the director looks ahead (capacity window).")]
    public float capacityWindow = 60f;

    [Serializable]
    public class LoadPhase
    {
        public string name;
        public float from;      // seconds since round start
        [Range(0f, 1.5f)] public float load; // wanted share of the capacity window that is busy
    }

    [Tooltip("Wanted player load over the round. Rush hours are announced in game.")]
    public List<LoadPhase> loadCurve = new List<LoadPhase>
    {
        new LoadPhase { name = "Opening", from = 0f, load = 0.35f },
        new LoadPhase { name = "Morning", from = 60f, load = 0.55f },
        new LoadPhase { name = "Lunch rush", from = 180f, load = 0.85f },
        new LoadPhase { name = "Afternoon", from = 250f, load = 0.6f },
        new LoadPhase { name = "Evening rush", from = 380f, load = 0.95f },
        new LoadPhase { name = "Late evening", from = 460f, load = 0.7f },
        new LoadPhase { name = "Closing time", from = 550f, load = 0.4f },
    };

    [Header("Quality (stars)")]
    public float[] starPayout = { 0f, 0.5f, 0.75f, 1f }; // index = stars left

    [Header("Random events (minimum gaps, seconds)")]
    public float kidGap = 50f;
    public float kitGap = 70f;
    public float vipGap = 90f;
    [Tooltip("Power cut: the breaker trips at most every N seconds (only while a machine is running).")]
    public float powerGap = 150f;
    [Tooltip("New-player help: an arrow points at the station a carried cloth goes to next.")]
    public bool guideArrows = true;
    [Tooltip("Number keys start the random events at once (1-9, 0, -, = in the order of the menu's event chips), in every " +
             "build - for testing and demos. Turn off for a build players get.")]
    public bool eventHotkeys = true;
    [Tooltip("Static cling (mixed event): at most every N seconds the players turn magnetic for staticTime seconds " +
             "and loose clothes they walk past stick to them in a chain (at most staticMax).")]
    public float staticGap = 85f;
    public float staticTime = 15f;
    public int staticMax = 4;
    [Tooltip("Blind steam (bad event): at most every N seconds steam hides what every cloth is for steamTime seconds.")]
    public float steamGap = 90f;
    public float steamTime = 10f;
    [Tooltip("Lavender haze (bad event): at most every N seconds the controls are reversed for lavenderTime seconds.")]
    public float lavenderGap = 75f;
    public float lavenderTime = 7f;
    [Tooltip("Overclock (mixed event): at most every N seconds a workshop machine runs overclockSpeed x faster for " +
             "overclockTime seconds; each finished cloth shoots out of its door: caught by a player with free hands " +
             "within overclockCatch units of the door, else it flies across the room onto the floor.")]
    public float overclockGap = 40f;
    public float overclockTime = 15f;
    [Tooltip("Overclock: seconds of warning (shaking, beeping, \"OVERCLOCK IN 3\") before it starts.")]
    public float overclockWarn = 3f;
    public float overclockSpeed = 4f;
    public float overclockCatch = 1.3f;
    [Tooltip("Foam (bad event): at most every N seconds a running washer foams over. foamBlobs clumps of bubbles land " +
             "in front of it and start creeping to the floor drain at once: very slowly at first, speeding up over " +
             "foamRamp seconds to foamFlow units per second. foamTime is a safety net: after it the rest hurries down.")]
    public float foamGap = 50f;
    public int foamBlobs = 55;
    public float foamRamp = 9f;
    public float foamFlow = 0.55f;
    public float foamTime = 40f;
    public float foamRadius = 2.6f;
    [Tooltip("On foam (ice physics): top speed x moveSpeed; how hard the keys push (x moveSpeed per second); how fast " +
             "the speed fades by itself (per second, low = keeps sliding); how much the feet skid sideways.")]
    public float foamSpeed = 1.9f;
    public float foamPush = 0.9f;
    public float foamDrag = 0.3f;
    public float foamWobble = 1.4f;
    [Tooltip("Wet shoes: the players stay slippery this many seconds after stepping off the foam.")]
    public float foamWetShoes = 0.6f;
    [Tooltip("Sliding on foam into a wall, a station or someone at least this fast (units/s) knocks the player dizzy " +
             "for foamStunTime seconds (stars round the head, can't move or work). A slide that hits nothing is just a slide.")]
    public float foamStunSpeed = 3.5f;
    public float foamStunTime = 1.6f;
    [Tooltip("Foam warning: the washer bubbles and shakes this many seconds before the foam bursts out.")]
    [Min(0.5f)] public float foamWarning = 1.6f;
    [Tooltip("Focus time (good event): at most every N seconds time stands still for focusTime seconds.")]
    public float focusGap = 110f;
    public float focusTime = 6f;
    [Tooltip("The players' speed while time stands still (1 = normal).")]
    [Range(0.1f, 1f)] public float focusPlayerSpeed = 0.35f;
    [Tooltip("Seconds of holding E at the breaker box to switch the power back on.")]
    public float breakerTime = 1.2f;
    [Tooltip("Events are skipped while the player load is above this (no pile-ups during a rush).")]
    public float eventMaxLoad = 0.9f;

    [Header("Event director: how often events come, and which one")]
    [Tooltip("On average one event every N seconds at intensity 1 (a random roll, so it varies).")]
    [Min(5f)] public float eventMeanGap = 26f;
    [Tooltip("Events never come closer than this to each other (seconds).")]
    public float eventMinSpacing = 12f;
    [Tooltip("No events in the first N seconds of a day.")]
    public float eventWarmup = 8f;
    [Tooltip("How busy the day is with events: x = at the start, y = in the middle, z = at closing time " +
             "(multiplies the event rate; smooth in between).")]
    public Vector3 eventIntensity = new Vector3(1f, 1.1f, 1.3f);
    [Tooltip("Endless mode has no closing time: it counts as 'late' after this many seconds.")]
    public float eventEndlessRamp = 360f;
    [Tooltip("An event that has not happened yet today is this many times as likely.")]
    [Min(1f)] public float eventUnseenBonus = 2f;
    [Tooltip("Each time an event happens it becomes this many times as likely (0.55 = about half as likely) ...")]
    [Range(0.05f, 1f)] public float eventRepeatFactor = 0.55f;
    [Tooltip("... and that wears off again: one repeat is forgotten every N seconds.")]
    [Min(1f)] public float eventForgetTime = 120f;
    [Tooltip("After an event, the same event waits at least this share of its gap (kidGap, foamGap ...).")]
    [Range(0f, 2f)] public float eventCooldownShare = 0.6f;
    [Tooltip("Per event: its base weight (all 1 = equally likely). The chance of an event = its share of the weights of " +
             "the events that can happen now, after freshness.")]
    public EventWeight[] eventWeights = EventWeight.Defaults();

    [Header("Timed helper events (nano detergent, double-deck basket)")]
    [Tooltip("Nano detergent (good event): at most every N seconds; for nanoDuration seconds wrong steps cost no star.")]
    [Min(5f)] public float nanoGap = 65f;
    [Min(1f)] public float nanoDuration = 24f;
    [Tooltip("Double-deck basket (good event): at most every N seconds; for basketDuration seconds a player carries up to 3 clothes.")]
    [Min(5f)] public float basketGap = 80f;
    [Min(1f)] public float basketDuration = 32f;
    [Tooltip("Power cut: the radius (units) of the light around each player while the workshop is dark.")]
    public float powerLightRadius = 1.4f;

    [Header("Shop & staff")]
    public int runnerHire = 200;
    public int folderHire = 150;
    public int wagePer30s = 15;
    public int machineUpgradePrice = 180;
    public int extraWasherPrice = 300;
    public int coffeePrice = 120;
    [Tooltip("Coffee corner: customers wait this much longer.")]
    public float coffeePatienceBonus = 0.25f;
}

/// <summary>How likely one random event is, next to the others (see RandomEventManager's event director).</summary>
[Serializable]
public class EventWeight
{
    public RandomEventManager.EventKind kind;
    [Min(0f)] public float weight = 1f;

    public EventWeight() { }
    public EventWeight(RandomEventManager.EventKind k, float w) { kind = k; weight = w; }

    /// <summary>Smooth through three values: a at 0, b at 0.5, c at 1.</summary>
    public static float Curve3(float a, float b, float c, float p)
    {
        p = Mathf.Clamp01(p);
        return p < 0.5f ? Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, p * 2f)) : Mathf.Lerp(b, c, Mathf.SmoothStep(0f, 1f, p * 2f - 1f));
    }

    /// <summary>Every event equally likely to begin with; what they are now comes from freshness.</summary>
    public static EventWeight[] Defaults()
    {
        var kinds = (RandomEventManager.EventKind[])Enum.GetValues(typeof(RandomEventManager.EventKind));
        var all = new EventWeight[kinds.Length];
        for (int i = 0; i < kinds.Length; i++) all[i] = new EventWeight(kinds[i], 1f);
        return all;
    }
}
