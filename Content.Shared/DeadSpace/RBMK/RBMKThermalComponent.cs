namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKThermalComponent : Component
{
    [DataField]
    public double Temperature = 293.15;

    [DataField]
    public double HeatCapacity = 10000.0;

    [DataField]
    public double ThermalConductivity = 100.0;
}
