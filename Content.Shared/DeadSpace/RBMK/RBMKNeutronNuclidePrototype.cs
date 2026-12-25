using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.RBMK.Prototypes;

[Prototype]
public sealed partial class RBMKNeutronNuclidePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public double AtomicMass;

    [DataField(required: true)]
    public RBMKNeutronGroupCrossSections Fast;

    [DataField(required: true)]
    public RBMKNeutronGroupCrossSections Thermal;

    [DataField]
    public double FastToThermal;
}

[DataDefinition]
public sealed partial class RBMKNeutronGroupCrossSections
{
    [DataField]
    public double Capture;

    [DataField]
    public double Fission;

    [DataField]
    public double Scattering;

    [DataField]
    public double NuBar;
}