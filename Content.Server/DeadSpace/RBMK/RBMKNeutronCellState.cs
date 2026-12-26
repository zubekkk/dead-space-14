using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKNeutronCellState
{
    private double _fastNorth;
    private double _fastSouth;
    private double _fastEast;
    private double _fastWest;

    private double _thermalNorth;
    private double _thermalSouth;
    private double _thermalEast;
    private double _thermalWest;

    public double FastNorth => _fastNorth;
    public double FastSouth => _fastSouth;
    public double FastEast => _fastEast;
    public double FastWest => _fastWest;

    public double ThermalNorth => _thermalNorth;
    public double ThermalSouth => _thermalSouth;
    public double ThermalEast => _thermalEast;
    public double ThermalWest => _thermalWest;

    public double FastNeutrons =>
        _fastNorth + _fastSouth + _fastEast + _fastWest;

    public double ThermalNeutrons =>
        _thermalNorth + _thermalSouth + _thermalEast + _thermalWest;

    public double TotalNeutrons => FastNeutrons + ThermalNeutrons;

    public void AddNeutrons(RBMKNeutronGroup group, double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
            return;

        var portion = amount / 4.0;

        AddNeutrons(group, RBMKNeutronDirection.North, portion);
        AddNeutrons(group, RBMKNeutronDirection.South, portion);
        AddNeutrons(group, RBMKNeutronDirection.East, portion);
        AddNeutrons(group, RBMKNeutronDirection.West, portion);
    }

    public void AddNeutrons(
        RBMKNeutronGroup group,
        RBMKNeutronDirection direction,
        double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
            return;

        switch (group, direction)
        {
            case (RBMKNeutronGroup.Fast, RBMKNeutronDirection.North):
                _fastNorth += amount;
                break;
            case (RBMKNeutronGroup.Fast, RBMKNeutronDirection.South):
                _fastSouth += amount;
                break;
            case (RBMKNeutronGroup.Fast, RBMKNeutronDirection.East):
                _fastEast += amount;
                break;
            case (RBMKNeutronGroup.Fast, RBMKNeutronDirection.West):
                _fastWest += amount;
                break;
            case (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.North):
                _thermalNorth += amount;
                break;
            case (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.South):
                _thermalSouth += amount;
                break;
            case (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.East):
                _thermalEast += amount;
                break;
            case (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.West):
                _thermalWest += amount;
                break;
        }
    }

    public double TakeNeutrons(RBMKNeutronGroup group, double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
            return 0.0;

        var remaining = amount;

        switch (group)
        {
            case RBMKNeutronGroup.Fast:
                remaining -= Take(ref _fastNorth, remaining);
                remaining -= Take(ref _fastSouth, remaining);
                remaining -= Take(ref _fastEast, remaining);
                remaining -= Take(ref _fastWest, remaining);
                break;

            case RBMKNeutronGroup.Thermal:
                remaining -= Take(ref _thermalNorth, remaining);
                remaining -= Take(ref _thermalSouth, remaining);
                remaining -= Take(ref _thermalEast, remaining);
                remaining -= Take(ref _thermalWest, remaining);
                break;
        }

        return amount - remaining;
    }

    public double TakeNeutrons(
        RBMKNeutronGroup group,
        RBMKNeutronDirection direction,
        double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
            return 0.0;

        return (group, direction) switch
        {
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.North) =>
                Take(ref _fastNorth, amount),
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.South) =>
                Take(ref _fastSouth, amount),
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.East) =>
                Take(ref _fastEast, amount),
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.West) =>
                Take(ref _fastWest, amount),
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.North) =>
                Take(ref _thermalNorth, amount),
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.South) =>
                Take(ref _thermalSouth, amount),
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.East) =>
                Take(ref _thermalEast, amount),
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.West) =>
                Take(ref _thermalWest, amount),
            _ => 0.0
        };
    }

    private static double Take(ref double available, double amount)
    {
        var taken = Math.Min(available, amount);
        available -= taken;

        return taken;
    }
}

