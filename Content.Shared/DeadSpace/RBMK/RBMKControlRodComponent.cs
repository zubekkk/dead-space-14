namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKControlRodComponent : Component
{
    [DataField]
    public float FastNeutronAbsorption;

    [DataField]
    public float ThermalNeutronAbsorption;
}