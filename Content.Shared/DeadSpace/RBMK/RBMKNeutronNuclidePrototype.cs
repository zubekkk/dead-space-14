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
    public RBMKNeutronCrossSectionGroup Fast;

    [DataField(required: true)]
    public RBMKNeutronCrossSectionGroup Thermal;
}

[DataDefinition]
public sealed partial class RBMKNeutronCrossSectionGroup
{
    [DataField]
    public double Absorption;

    [DataField]
    public double Fission;

    [DataField]
    public double Scattering;

    [DataField]
    public double Downscatter;

    [DataField]
    public double AverageNeutronsPerFission;
}