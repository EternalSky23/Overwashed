using UnityEngine;

/// <summary>
/// Anything the player can carry (clothes, upgrade kits). Tools always use the player's hands.
/// </summary>
public interface IHoldable
{
    Transform transform { get; }
    GameObject gameObject { get; }

    /// <summary>The station this item sits on, null when held or lying on the floor.</summary>
    Station CurrentStation { get; set; }

    void AttachTo(Transform anchor, int sortingOrder);
    void Detach();
}
