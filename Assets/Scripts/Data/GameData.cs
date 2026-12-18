using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loads the ScriptableObject data (Assets/Resources/Data/...). Falls back to built-in defaults,
/// so the game also runs before the assets have been created.
/// </summary>
public static class GameData
{
    private static BalanceConfig balance;
    private static readonly Dictionary<ClothType, ClothData> clothes = new Dictionary<ClothType, ClothData>();

    public static BalanceConfig Balance
    {
        get
        {
            if (balance == null)
            {
                balance = Resources.Load<BalanceConfig>("Data/Balance");
                if (balance == null) balance = ScriptableObject.CreateInstance<BalanceConfig>();
            }
            return balance;
        }
    }

    /// <summary>The day being played (0-based), set by the day select screen.</summary>
    public static int DayIndex;
    /// <summary>1 or 2 players (two on one keyboard), chosen on the day select screen.</summary>
    public static int Players = 1;
    /// <summary>Two players earn more: the star goals are this much higher.</summary>
    public static float StarScale => Players > 1 ? 1.8f : 1f;
    /// <summary>Two players get more customers: the shop's wanted load, the open orders and the gap between
    /// customers scale by this (2x for now - the final number is still to be tuned).</summary>
    public static float CustomerScale => Players > 1 ? 2f : 1f;

    /// <summary>Tests and screenshots: no day, everything in it (the old 10-minute round).</summary>
    public static bool FreePlay;

    public static int DayCount => Balance.days != null ? Balance.days.Count : 0;

    /// <summary>Playing the endless mode (no closing time) instead of a day.</summary>
    public static bool Endless;

    /// <summary>Today's settings, or null in free play.</summary>
    public static DayConfig Day
    {
        get
        {
            if (FreePlay) return null;
            if (Endless) return Balance.endless != null && Balance.endless.endless ? Balance.endless : (Balance.endless = DayConfig.EndlessDefault());
            if (DayCount == 0) return null;
            return Balance.days[Mathf.Clamp(DayIndex, 0, DayCount - 1)];
        }
    }

    public static ClothData Cloth(ClothType type)
    {
        if (clothes.TryGetValue(type, out var d) && d != null) return d;
        d = Resources.Load<ClothData>("Data/Cloth_" + type);
        if (d == null) d = DefaultCloth(type);
        clothes[type] = d;
        return d;
    }

    public static IEnumerable<ClothType> AllTypes()
    {
        yield return ClothType.TShirt;
        yield return ClothType.Shirt;
        yield return ClothType.Sweater;
        yield return ClothType.Suit;
    }

    /// <summary>Defaults (also used by the editor to create the assets).</summary>
    public static ClothData DefaultCloth(ClothType type)
    {
        var d = ScriptableObject.CreateInstance<ClothData>();
        d.type = type;
        d.name = "Cloth_" + type;
        switch (type)
        {
            case ClothType.Shirt:
                d.displayName = "Shirt";
                d.procedure = new List<ProcessStep> { ProcessStep.MachineWash, ProcessStep.AirDry, ProcessStep.Iron, ProcessStep.Fold };
                d.profit = 90; d.compensation = 60; d.score = 150; d.stainChance = 0.35f; d.unlockAfter = 0f; d.weight = 1f;
                break;
            case ClothType.Sweater:
                d.displayName = "Sweater";
                d.procedure = new List<ProcessStep> { ProcessStep.HandWash, ProcessStep.AirDry, ProcessStep.Fold };
                d.profit = 100; d.compensation = 80; d.score = 160; d.stainChance = 0f; d.unlockAfter = 60f; d.weight = 0.8f;
                break;
            case ClothType.Suit:
                d.displayName = "Suit";
                d.procedure = new List<ProcessStep> { ProcessStep.DryClean, ProcessStep.Iron, ProcessStep.Fold };
                d.profit = 140; d.compensation = 120; d.score = 220; d.stainChance = 0.3f; d.unlockAfter = 120f; d.weight = 0.7f;
                break;
            default:
                d.displayName = "T-shirt";
                d.procedure = new List<ProcessStep> { ProcessStep.MachineWash, ProcessStep.MachineDry, ProcessStep.Fold };
                d.profit = 60; d.compensation = 40; d.score = 100; d.stainChance = 0.35f; d.unlockAfter = 0f; d.weight = 1.2f;
                break;
        }
        return d;
    }
}
