namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKNeutronCellState
{
    public double FastNeutrons { get; private set; }

    public double ThermalNeutrons { get; private set; }

    public double TotalNeutrons => FastNeutrons + ThermalNeutrons;

    public void AddNeutrons(RBMKNeutronGroup group, double amount)
    {
        if (amount <= 0.0)
            return;

        switch (group)
        {
            case RBMKNeutronGroup.Fast:
                FastNeutrons += amount;
                break;

            case RBMKNeutronGroup.Thermal:
                ThermalNeutrons += amount;
                break;
        }
    }

    public double TakeNeutrons(RBMKNeutronGroup group, double amount)
    {
        if (amount <= 0.0)
            return 0.0;

        switch (group)
        {
            case RBMKNeutronGroup.Fast:
            {
                var taken = Math.Min(FastNeutrons, amount);
                FastNeutrons -= taken;
                return taken;
            }

            case RBMKNeutronGroup.Thermal:
            {
                var taken = Math.Min(ThermalNeutrons, amount);
                ThermalNeutrons -= taken;
                return taken;
            }

            default:
                return 0.0;
        }
    }
}