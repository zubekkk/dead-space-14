namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKFuelRodComponent : Component
{
    [DataField]
    public float U235;

    [DataField]
    public float U238;

    [DataField]
    public float U239;

    [DataField]
    public float Np239;

    [DataField]
    public float Pu239;

    [DataField]
    public float FissionProducts;

    [DataField]
    public float Burnup;

    [DataField]
    public float Temperature = 293.15f;
}
