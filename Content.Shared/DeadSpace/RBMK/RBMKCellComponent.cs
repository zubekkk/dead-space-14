
namespace Content.Shared.DeadSpace.RBMK;

public enum RBMKCellMaterial : byte
{
    Structure,
    FuelChannel,
    Graphite,
    Reflector,
    NeutronAbsorber,
    ControlRodChannel,
    SteamChannel,
}

[RegisterComponent]
public sealed partial class RBMKCellComponent : Component
{
    [DataField]
    public RBMKCellMaterial Type = RBMKCellMaterial.Structure;
}
