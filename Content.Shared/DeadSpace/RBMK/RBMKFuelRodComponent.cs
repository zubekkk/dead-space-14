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
    public float Temperature = 293.15f;
}
