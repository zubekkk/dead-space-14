using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKControlPanelComponent : Component
{
    public EntityUid? LinkedCell;
}

[Serializable, NetSerializable]
public enum RBMKControlPanelUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class RBMKControlPanelBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly List<RBMKControlRodUiEntry> Rods;

    public RBMKControlPanelBoundUserInterfaceState(List<RBMKControlRodUiEntry> rods)
    {
        Rods = rods;
    }
}

[Serializable, NetSerializable]
public sealed class RBMKControlRodUiEntry
{
    public readonly NetEntity Rod;
    public readonly float Insertion;
    public readonly float TargetInsertion;

    public RBMKControlRodUiEntry(
        NetEntity rod,
        float insertion,
        float targetInsertion)
    {
        Rod = rod;
        Insertion = insertion;
        TargetInsertion = targetInsertion;
    }
}

[Serializable, NetSerializable]
public sealed class RBMKSetControlRodTargetMessage : BoundUserInterfaceMessage
{
    public readonly NetEntity Rod;
    public readonly float TargetInsertion;

    public RBMKSetControlRodTargetMessage(NetEntity rod, float targetInsertion)
    {
        Rod = rod;
        TargetInsertion = targetInsertion;
    }
}
