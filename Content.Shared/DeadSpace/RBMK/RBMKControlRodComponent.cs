
namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKControlRodComponent : Component
{
    [DataField]
    public float Insertion;

    [DataField]
    public float TargetInsertion;

    [DataField]
    public float MovementSpeed = 10f;

    [DataField]
    public float FastNeutronAbsorption;

    [DataField]
    public float ThermalNeutronAbsorption;
}
