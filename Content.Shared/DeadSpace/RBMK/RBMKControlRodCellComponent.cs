namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKControlRodCellComponent : Component
{
    [DataField]
    public float Insertion;

    [DataField]
    public float TargetInsertion;

    [DataField]
    public float MovementSpeed = 10f;
}