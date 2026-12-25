using Content.Shared.DeadSpace.RBMK.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKNeutronMaterialComponent : Component
{
    [DataField(required: true)]
    public ProtoId<RBMKNeutronMaterialPrototype> Material = default!;
}