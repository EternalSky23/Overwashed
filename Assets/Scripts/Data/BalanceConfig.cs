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
    [Header("Round")]
    public float roundLength = 600f;
    [Tooltip("The round is one shop day: the clocks run from opening to closing time over roundLength.")]
    public float openHour = 9f;
    public float closeHour = 18f;
    public int startingCash = 500;

    [Header("Machine times (passive, seconds)")]
    public float washerTime = 8f;
    public float dryerTime = 8f;
    public float dryCleanTime = 10f;
    public float airDryTime = 10f;
    [Tooltip("A finished machine adds a defect every N seconds until it is emptied.")]
    public float machineOverdue = 20f;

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
    public float jamGap = 75f;
    public float spillGap = 65f;
    public float vipGap = 90f;
    [Tooltip("Events are skipped while the player load is above this (no pile-ups during a rush).")]
    public float eventMaxLoad = 0.9f;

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
