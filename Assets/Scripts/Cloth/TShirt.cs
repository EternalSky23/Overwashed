using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedure, prices and spawn settings come from ClothData (Resources/Data/Cloth_*.asset).
/// T-shirt: (stain) -> washer -> dryer -> fold</summary>
public class TShirt : ClothBase
{
    public override ClothType Type => ClothType.TShirt;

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
            case ProcessStep.Fold: return "T-shirt folded while still wet - it went moldy!";
            case ProcessStep.Iron: return "T-shirt print melted under the iron!";
        }
        return base.WrongStepReason(step);
    }
}
