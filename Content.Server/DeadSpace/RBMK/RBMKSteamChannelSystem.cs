using Content.Server.Atmos.EntitySystems;
using Content.Server.Atmos.Piping.Components;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKSteamChannelSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RBMKSteamChannelComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);
    }

    private void OnAtmosUpdate(EntityUid uid, RBMKSteamChannelComponent component, ref AtmosDeviceUpdateEvent args)
    {
        if (component.Initialized)
            return;

        if (!_nodeContainer.TryGetNode(uid, component.InletName, out PipeNode? inlet))
            return;

        var mixture = inlet.Air;
        if (ReferenceEquals(mixture, GasMixture.SpaceGas))
            return;

        if (component.InitialMixture.TotalMoles > 0f)
            _atmosphereSystem.Merge(mixture, component.InitialMixture.Clone());

        component.Initialized = true;
    }
}
