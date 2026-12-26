namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKFuelRodComponent : Component
{
    [DataField]
    public double U235;

    [DataField]
    public double U238;

    [DataField]
    public double U239;

    [DataField]
    public double Np239;

    [DataField]
    public double Pu239;

    [DataField]
    public double FissionProducts;

    [DataField]
    public double Burnup;

    [DataField]
    public double Temperature = 293.15;

    [DataField]
    public double HeatCapacity = 200000.0;

    [DataField]
    public double ThermalConductivity = 8000.0;

    [DataField]
    public double ThermalNeutronAbsorption = 0.8;

    [DataField]
    public double FuelConsumptionPerFission = 0.000001;

    [DataField]
    public double NeutronsPerFission = 2.5;
}