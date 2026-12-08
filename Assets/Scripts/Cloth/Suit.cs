using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedure, prices and spawn settings come from ClothData (Resources/Data/Cloth_*.asset).
/// Suit: (stain) -> dry clean -> iron -> fold. Water ruins it.</summary>
public class Suit : ClothBase
{
    public override ClothType Type => ClothType.Suit;

    public override void Wash(WashMethod method, Dictionary<string, object> args)
    {
        TryProcess(ProcessStepUtil.ToStep(method));
    }

    public override void Dry(DryMethod method, Dictionary<string, object> args)
    {
        TryProcess(ProcessStepUtil.ToStep(method));
    }

    protected override string WrongStepReason(ProcessStep step)
    {
        switch (step)
        {
            case ProcessStep.MachineWash:
            case ProcessStep.HandWash: return "Suit soaked in water - it lost its shape!";
            case ProcessStep.MachineDry: return "Suit shrank in the dryer!";
        }
        return base.WrongStepReason(step);
    }
}
