namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKNeutronSourceComponent : Component
{
    [DataField]
    public double NeutronsPerSecond = 10.0;
}