using UnityEngine;

/// <summary>A plain table to temporarily put things on (also damaged / ruined clothes and kits). Kids can reach it.
/// Holding something at a full table swaps it with what is there.</summary>
public class TableStation : Station
{
    protected override float ClothSquash => 0.78f; // lying flat on the top

    public override bool KidCanReach => true;
    public override bool CanBurn => true;
    protected override bool AcceptsDefective => true;
    protected override bool AcceptsBroken => true;
    protected override bool AcceptsKit => true;

    public void Init()
    {
        UseBoxShadow(0.1f, 0.55f); // under the top, between the legs
        AddSlot(ThirdPartyArt.Enabled ? Vector2.zero : new Vector2(0f, 0.22f), new Vector2(0f, 0.95f)); // middle of the table top
    }
}
