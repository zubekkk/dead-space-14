namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKNeutronMaterialComponent : Component
{
    [DataField]
    public double MassDensity;

    [DataField]
    public Dictionary<string, double> NuclideFractions = new();
}