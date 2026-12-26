using Content.Shared.Atmos;

namespace Content.Shared.DeadSpace.RBMK;

[RegisterComponent]
public sealed partial class RBMKSteamChannelComponent : Component
{
    [DataField]
    public string InletName = "pipe";

    [DataField]
    public double HeatTransferCoefficient = 200.0;

    [DataField]
    public GasMixture InitialMixture = new();

    [DataField]
    public bool Initialized;
}
