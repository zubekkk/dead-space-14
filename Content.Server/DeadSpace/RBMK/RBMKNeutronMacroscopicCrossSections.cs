namespace Content.Server.DeadSpace.RBMK;

public readonly struct RBMKNeutronMacroscopicCrossSections
{
    public double FastCapture { get; }
    public double FastFission { get; }
    public double FastScattering { get; }
    public double FastToThermal { get; }
    public double FastNeutronProduction { get; }

    public double ThermalCapture { get; }
    public double ThermalFission { get; }
    public double ThermalScattering { get; }
    public double ThermalNeutronProduction { get; }

    public double FastAbsorption => FastCapture + FastFission;
    public double ThermalAbsorption => ThermalCapture + ThermalFission;
    public double TotalAbsorption => FastAbsorption + ThermalAbsorption;

    public RBMKNeutronMacroscopicCrossSections(
        double fastCapture,
        double fastFission,
        double fastScattering,
        double fastToThermal,
        double fastNeutronProduction,
        double thermalCapture,
        double thermalFission,
        double thermalScattering,
        double thermalNeutronProduction)
    {
        FastCapture = fastCapture;
        FastFission = fastFission;
        FastScattering = fastScattering;
        FastToThermal = fastToThermal;
        FastNeutronProduction = fastNeutronProduction;
        ThermalCapture = thermalCapture;
        ThermalFission = thermalFission;
        ThermalScattering = thermalScattering;
        ThermalNeutronProduction = thermalNeutronProduction;
    }
}