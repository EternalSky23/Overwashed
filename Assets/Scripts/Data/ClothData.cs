using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Designer-editable definition of one cloth type (idea taken from the order-and-garment-system branch:
/// the procedure lives in a ScriptableObject instead of being hard-coded).
/// Assets live in Assets/Resources/Data/ (created by Overwashed > Setup Prototype Scenes).
/// If an asset is missing the defaults in <see cref="GameData"/> are used.
/// </summary>
[CreateAssetMenu(fileName = "Cloth_", menuName = "Overwashed/Cloth Data")]
public class ClothData : ScriptableObject
{
    public ClothType type;
    public string displayName = "Cloth";

    [Tooltip("Correct order of steps (without the optional stain removal).")]
    public List<ProcessStep> procedure = new List<ProcessStep>();

    [Header("Money")]
    public int profit = 60;
    [Tooltip("Paid to the customer when the cloth is ruined or the customer leaves angry.")]
    public int compensation = 40;
    public int score = 100;

    [Header("Spawning")]
    [Tooltip("Chance that a new order of this type arrives with a stain.")]
    [Range(0f, 1f)] public float stainChance = 0.35f;
    [Tooltip("Round time (seconds since start) after which this cloth starts to appear.")]
    public float unlockAfter = 0f;
    [Tooltip("Relative weight when picking a random cloth type.")]
    public float weight = 1f;
}
