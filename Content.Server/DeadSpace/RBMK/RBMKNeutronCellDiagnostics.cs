namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKNeutronCellDiagnostics
{
    public double FastAbsorbed;
    public double ThermalAbsorbed;
    public double Moderated;
    public double Fissions;
    public double Generated;

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;
}
