namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKNeutronPropertiesComponent : Component
{
    [DataField]
    public double FastScatteringRate;

    [DataField]
    public double FastToThermalRate;

    [DataField]
    public double FastAbsorptionRate;

    [DataField]
    public double ThermalScatteringRate;

    [DataField]
    public double ThermalAbsorptionRate;
}