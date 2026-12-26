namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKThermalCellDiagnostics
{
    public double HeatFromFission;
    public double HeatToNeighbors;
    public double HeatFromNeighbors;
    public double HeatToSteam;
    public double HeatFromFuel;
    public double HeatToChannel;

    public double NetBalance => HeatFromFission + HeatFromNeighbors + HeatFromFuel - HeatToNeighbors - HeatToSteam - HeatToChannel;
}

public readonly record struct RBMKThermalNeighborTransfer(
    EntityUid Neighbor,
    Vector2i NeighborPosition,
    double NeighborTemperature,
    double DeltaT,
    double Conductance,
    double EnergyTransferredToNeighbor);
