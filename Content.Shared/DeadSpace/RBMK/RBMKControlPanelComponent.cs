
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
    public readonly bool HasReactor;
    public readonly NetEntity Grid;
    public readonly int ReactorId;
    public readonly List<RBMKNeutronCellUiEntry> NeutronCells;

    public RBMKControlPanelBoundUserInterfaceState(
        List<RBMKControlRodChannelUiEntry> channels,
        bool hasReactor,
        NetEntity grid,
        int reactorId,
        List<RBMKNeutronCellUiEntry> neutronCells)
    {
        Channels = channels;
        HasReactor = hasReactor;
        Grid = grid;
        ReactorId = reactorId;
        NeutronCells = neutronCells;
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
public sealed class RBMKNeutronCellUiEntry
{
    public readonly Vector2i Position;
    public readonly RBMKCellType CellType;

    public readonly double FastNorth;
    public readonly double FastSouth;
    public readonly double FastEast;
    public readonly double FastWest;

    public readonly double ThermalNorth;
    public readonly double ThermalSouth;
    public readonly double ThermalEast;
    public readonly double ThermalWest;

    public double FastNeutrons =>
        FastNorth + FastSouth + FastEast + FastWest;

    public double ThermalNeutrons =>
        ThermalNorth + ThermalSouth + ThermalEast + ThermalWest;

    public RBMKNeutronCellUiEntry(
        Vector2i position,
        RBMKCellType cellType,
        double fastNorth,
        double fastSouth,
        double fastEast,
        double fastWest,
        double thermalNorth,
        double thermalSouth,
        double thermalEast,
        double thermalWest)
    {
        Position = position;
        CellType = cellType;

        FastNorth = fastNorth;
        FastSouth = fastSouth;
        FastEast = fastEast;
        FastWest = fastWest;

        ThermalNorth = thermalNorth;
        ThermalSouth = thermalSouth;
        ThermalEast = thermalEast;
        ThermalWest = thermalWest;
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
