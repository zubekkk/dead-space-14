using Content.Shared.Atmos;
using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.RBMK;

[Serializable, NetSerializable]
public sealed class RBMKDebugSnapshotMessage : EuiMessageBase
{
    public RBMKDebugSnapshot Snapshot;

    public RBMKDebugSnapshotMessage(RBMKDebugSnapshot snapshot)
    {
        Snapshot = snapshot;
    }
}

[Serializable, NetSerializable]
public sealed class RBMKDebugSelectReactorMessage : EuiMessageBase
{
    public int ReactorId;
    public RBMKDebugSelectReactorMessage(int reactorId) { ReactorId = reactorId; }
}

[Serializable, NetSerializable]
public sealed class RBMKDebugSelectCellMessage : EuiMessageBase
{
    public Vector2i Position;
    public bool Clear;
    public RBMKDebugSelectCellMessage(Vector2i position, bool clear = false)
    {
        Position = position;
        Clear = clear;
    }
}

[Serializable, NetSerializable]
public sealed class RBMKDebugSetPausedMessage : EuiMessageBase
{
    public bool Paused;
    public RBMKDebugSetPausedMessage(bool paused) { Paused = paused; }
}

[Serializable, NetSerializable]
public sealed class RBMKDebugRequestSnapshotMessage : EuiMessageBase
{
}

[Serializable, NetSerializable]
public sealed class RBMKDebugExportSnapshotMessage : EuiMessageBase
{
}

[Serializable, NetSerializable]
public sealed class RBMKDebugExportResultMessage : EuiMessageBase
{
    public string Text;
    public RBMKDebugExportResultMessage(string text) { Text = text; }
}

[Serializable, NetSerializable]
public sealed record RBMKDebugReactorSummary(
    int ReactorId,
    NetEntity Grid,
    int CellCount,
    int FuelChannels,
    int Graphite,
    int Reflectors,
    int Absorbers,
    int ControlRodChannels,
    int SteamChannels,
    int NeutronSources,
    int VacuumCells);

[Serializable, NetSerializable]
public sealed record RBMKDebugSnapshot(
    TimeSpan Timestamp,
    bool Paused,
    List<RBMKDebugReactorSummary> Reactors,
    int SelectedReactorId,
    Vector2i? SelectedCell,
    RBMKDebugReactorState? Reactor);

[Serializable, NetSerializable]
public sealed record RBMKDebugReactorState(
    int ReactorId,
    NetEntity Grid,
    int CellCount,
    int FuelChannels,
    int Graphite,
    int Reflectors,
    int Absorbers,
    int ControlRodChannels,
    int SteamChannels,
    int NeutronSources,
    int VacuumCells,
    int MinX,
    int MaxX,
    int MinY,
    int MaxY,
    double ThermalPower,
    double AverageTemperature,
    double MaximumTemperature,
    double AverageNeutronFlux,
    double MaximumNeutronFlux,
    double FastFlux,
    double ThermalFlux,
    double FastAbsorbed,
    double ThermalAbsorbed,
    double TotalAbsorbed,
    double ModeratedNeutrons,
    double NeutronsGenerated,
    double FissionCount,
    double FissionEnergy,
    double TotalThermalEnergy,
    double FuelTemperatureAverage,
    double FuelTemperatureMaximum,
    double CellTemperatureAverage,
    double CellTemperatureMaximum,
    double SteamTemperatureAverage,
    double SteamTemperatureMaximum,
    double FastLeakage,
    double ThermalLeakage,
    double TotalLeakage,
    double KEffEstimate,
    double SimulationTime,
    int PacketsInFlight,
    List<RBMKDebugCellState> Cells,
    List<RBMKDebugPacketState> Packets,
    List<RBMKDebugDiagnostic> Diagnostics,
    RBMKDebugSelectedCellDetails? SelectedDetails);

[Serializable, NetSerializable]
public sealed record RBMKDebugCellState(
    Vector2i Position,
    RBMKCellType CellType,
    double FastNorth,
    double FastSouth,
    double FastEast,
    double FastWest,
    double ThermalNorth,
    double ThermalSouth,
    double ThermalEast,
    double ThermalWest,
    double FastAbsorbed,
    double ThermalAbsorbed,
    double Moderated,
    double Generated,
    double Fissions,
    double Temperature,
    double HeatCapacity,
    double ThermalConductivity,
    double NetHeatBalance,
    double HeatToSteam,
    bool HasFuelRod,
    bool HasControlRod,
    float ControlRodInsertion,
    float ControlRodTargetInsertion,
    float ControlRodSpeed,
    double ControlRodFastAbsorption,
    double ControlRodThermalAbsorption,
    bool IsSteamChannel,
    bool SteamConnected,
    double SteamTemperature,
    double SteamPressureKpa,
    double SteamTotalMoles,
    double SteamVolume,
    double SteamWaterVaporMoles,
    double SteamHeatCapacity,
    double SteamThermalEnergy,
    double SteamHeatTransferredLastStep);

[Serializable, NetSerializable]
public sealed record RBMKDebugPacketState(
    NetEntity Grid,
    Vector2i Destination,
    RBMKNeutronDirection Direction,
    RBMKNeutronGroup Group,
    double Amount,
    double ArrivalTime,
    double TravelTime);

[Serializable, NetSerializable]
public sealed record RBMKDebugSelectedCellDetails(
    Vector2i Position,
    RBMKCellType CellType,
    RBMKDebugFuelState? Fuel,
    RBMKDebugSteamState? Steam,
    List<RBMKDebugNeighborTransfer> NeighborTransfers,
    RBMKDebugControlRodState? ControlRod);

[Serializable, NetSerializable]
public sealed record RBMKDebugFuelState(
    double U235,
    double U238,
    double U239,
    double Np239,
    double Pu239,
    double FissionProducts,
    double Burnup,
    double Temperature,
    double HeatCapacity,
    double ThermalConductivity,
    double ThermalNeutronAbsorption,
    double FuelConsumptionPerFission,
    double NeutronsPerFission);

[Serializable, NetSerializable]
public sealed record RBMKDebugSteamState(
    bool HasPipeNode,
    bool ConnectedToPipeNet,
    string PipeNodeName,
    string? PipeNetId,
    bool SameMixtureAsOtherChannels,
    double Temperature,
    double PressureKpa,
    double TotalMoles,
    double Volume,
    double HeatCapacity,
    double ThermalEnergy,
    double WaterVaporMoles,
    double NitrogenMoles,
    double OxygenMoles,
    double CarbonDioxideMoles,
    double PlasmaMoles,
    double TritiumMoles,
    double SteamHeatTransferredLastStep,
    bool Initialized);

[Serializable, NetSerializable]
public sealed record RBMKDebugNeighborTransfer(
    Vector2i NeighborPosition,
    double NeighborTemperature,
    double DeltaT,
    double Conductance,
    double EnergyTransferredToNeighbor);

[Serializable, NetSerializable]
public sealed record RBMKDebugControlRodState(
    bool HasPhysicalRod,
    float Insertion,
    float TargetInsertion,
    float MovementSpeed,
    double FastNeutronAbsorption,
    double ThermalNeutronAbsorption);

[Serializable, NetSerializable]
public enum RBMKDebugDiagnosticLevel : byte
{
    Info,
    Warning,
    Error
}

[Serializable, NetSerializable]
public sealed record RBMKDebugDiagnostic(
    RBMKDebugDiagnosticLevel Level,
    string Title,
    string Description,
    Vector2i? Position);
