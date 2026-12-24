
namespace Content.Shared.DeadSpace.RBMK;

public enum RBMKCellType : byte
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
    public RBMKCellType CellType = RBMKCellType.Structure;
}
