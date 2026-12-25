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
    public readonly List<RBMKControlRodChannelUiEntry> Channels;

    public RBMKControlPanelBoundUserInterfaceState(
        List<RBMKControlRodChannelUiEntry> channels)
    {
        Channels = channels;
    }
}

[Serializable, NetSerializable]
public sealed class RBMKControlRodChannelUiEntry
{
    public readonly NetEntity Channel;
    public readonly float Insertion;
    public readonly float TargetInsertion;
    public readonly bool HasRod;

    public RBMKControlRodChannelUiEntry(
        NetEntity channel,
        float insertion,
        float targetInsertion,
        bool hasRod)
    {
        Channel = channel;
        Insertion = insertion;
        TargetInsertion = targetInsertion;
        HasRod = hasRod;
    }
}

[Serializable, NetSerializable]
public sealed class RBMKSetControlRodTargetMessage : BoundUserInterfaceMessage
{
    public readonly NetEntity Channel;
    public readonly float TargetInsertion;

    public RBMKSetControlRodTargetMessage(
        NetEntity channel,
        float targetInsertion)
    {
        Channel = channel;
        TargetInsertion = targetInsertion;
    }
}