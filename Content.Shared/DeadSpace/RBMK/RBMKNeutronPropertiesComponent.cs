namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKNeutronPropertiesComponent : Component
{
    [DataField]
    public double FastTravelTime = 0.1;

    [DataField]
    public double ThermalTravelTime = 0.2;
}