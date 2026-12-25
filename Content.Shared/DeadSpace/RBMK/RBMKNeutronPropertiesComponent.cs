namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKNeutronPropertiesComponent : Component
{
    [DataField]
    public double FastTravelTime = 0.1;

    [DataField]
    public double ThermalTravelTime = 0.2;

    [DataField]
    public double FastScattering;

    [DataField]
    public double FastModeration;

    [DataField]
    public double FastAbsorption;

    [DataField]
    public double ThermalScattering;

    [DataField]
    public double ThermalAbsorption;
}