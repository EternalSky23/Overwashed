using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedure, prices and spawn settings come from ClothData (Resources/Data/Cloth_*.asset).
/// Shirt: (stain) -> washer -> drying rack -> iron -> fold</summary>
public class Shirt : ClothBase
{
    public override ClothType Type => ClothType.Shirt;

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
            case ProcessStep.MachineDry: return "Shirt wrinkled beyond saving in the dryer!";
            case ProcessStep.Fold: return "Shirt folded too early - ruined!";
        }
        return base.WrongStepReason(step);
    }
}
