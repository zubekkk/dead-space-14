
namespace Content.Server.DeadSpace.RBMK;

public struct RBMKNeutronInteractionResult
{
    public double FastScattered { get; private set; }
    public double FastDownscattered { get; private set; }
    public double FastAbsorbed { get; private set; }

    public double ThermalScattered { get; private set; }
    public double ThermalAbsorbed { get; private set; }

    public double TotalScattered => FastScattered + ThermalScattered;

    public double TotalDownscattered => FastDownscattered;

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;

    public double TotalReacted =>
        TotalScattered + TotalDownscattered + TotalAbsorbed;

    internal void AddFastScattered(double amount)
    {
        FastScattered += amount;
    }

    internal void AddFastDownscattered(double amount)
    {
        FastDownscattered += amount;
    }

    internal void AddFastAbsorbed(double amount)
    {
        FastAbsorbed += amount;
    }

    internal void AddThermalScattered(double amount)
    {
        ThermalScattered += amount;
    }

    internal void AddThermalAbsorbed(double amount)
    {
        ThermalAbsorbed += amount;
    }
}
