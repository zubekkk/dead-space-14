using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKNeutronInteractionSystem : EntitySystem
{
    public double FastAbsorbed { get; private set; }

    public double ThermalAbsorbed { get; private set; }

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;

    public RBMKNeutronInteractionResult LastStep { get; private set; }

    public RBMKNeutronInteractionResult ProcessStep(
        IEnumerable<KeyValuePair<(EntityUid Grid, Vector2i Position), RBMKNeutronCellState>> cellStates,
        double deltaTime)
    {
        LastStep = default;
        return LastStep;
    }
}