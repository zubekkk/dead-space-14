using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.RBMK.Prototypes;

[Prototype]
public sealed partial class RBMKNeutronMaterialPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public double MassDensity;

    [DataField(required: true)]
    public Dictionary<ProtoId<RBMKNeutronNuclidePrototype>, double> Nuclides = new();
}