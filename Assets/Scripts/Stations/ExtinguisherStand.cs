using UnityEngine;

/// <summary>
/// Where the fire extinguisher hangs (in the workshop, against the left wall). Space: take it / hang it back.
/// </summary>
public class ExtinguisherStand : Station
{
    private Slot hook;

    public FireExtinguisher Extinguisher { get; private set; }
    public bool HasExtinguisher => !hook.IsEmpty;

    public void Init()
    {
        hook = AddSlot(new Vector2(0f, -0.2f), new Vector2(0f, 0.9f));
        Extinguisher = FireExtinguisher.Create();
        Place(Extinguisher, hook);
    }

    protected override bool ClothLiesFlat => false;

    public override void Interact(PlayerController player)
    {
        if (player.Held is FireExtinguisher)
        {
            Place(player.Release(), hook);
            HUD.Toast("Extinguisher back on its stand.", HUD.Info);
            return;
        }
        if (player.IsHolding)
        {
            HUD.Toast(hook.IsEmpty ? "The extinguisher is not here - someone is carrying it." : "Your hands are full - put that down first.", HUD.Warn);
            return;
        }
        if (hook.IsEmpty) return;
        player.Hold(Take(hook));
        HUD.Toast(StationFire.BurningCount > 0 ? "Got the extinguisher! Hold E at the fire to spray it." : "Got the extinguisher. Hang it back here when you're done (Space).", HUD.Info);
    }
}
