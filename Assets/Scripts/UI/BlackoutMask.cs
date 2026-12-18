using UnityEngine;

/// <summary>
/// Spotlights in the dark (by tonyxax; used by the power cut): put on a SpriteRenderer that darkens a room, it cuts
/// a round light around each player (one per player in co-op) with the "Overwashed/BlackoutMask" shader, in world
/// units, so only that room is dark and the lights follow the players. Without the shader the veil stays as it is.
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class BlackoutMask : MonoBehaviour
{
    private static readonly int FirstSpot = Shader.PropertyToID("_Spotlight1");
    private static readonly int SecondSpot = Shader.PropertyToID("_Spotlight2");

    /// <summary>Radius of the light around each player (units); 0 turns the lights off (all dark).</summary>
    public float Radius = 1.4f;

    private Material mask;

    /// <summary>The spotlight material is in use (the shader loaded and is supported).</summary>
    public bool Working => mask != null;

    public static BlackoutMask Attach(SpriteRenderer veil, float radius)
    {
        var m = veil.gameObject.AddComponent<BlackoutMask>();
        m.Radius = radius;
        var shader = Resources.Load<Shader>("BlackoutMask");
        if (shader != null && shader.isSupported)
        {
            m.mask = new Material(shader);
            veil.sharedMaterial = m.mask;
        }
        return m;
    }

    /// <summary>Spotlight i as the shader gets it: world x, y, radius (radius 0 = no such player).</summary>
    public Vector4 Spot(int index)
    {
        var players = PlayerController.All;
        if (index >= players.Count || players[index] == null) return Vector4.zero;
        var c = players[index].transform.position + Vector3.up * 0.12f;
        return new Vector4(c.x, c.y, Radius, 0f);
    }

    private void LateUpdate()
    {
        if (mask == null) return;
        mask.SetVector(FirstSpot, Spot(0));
        mask.SetVector(SecondSpot, Spot(1));
    }

    private void OnDestroy()
    {
        if (mask != null) Destroy(mask);
    }
}
