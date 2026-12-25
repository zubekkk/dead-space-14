using System.Linq;
using Content.Shared.DeadSpace.RBMK;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKControlPanelSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private RBMKControlPanelLinkSystem _linkSystem = default!;
    [Dependency] private RBMKControlRodSystem _rodSystem = default!;
    [Dependency] private RBMKNeutronTransportSystem _neutronTransport = default!;

    private static readonly TimeSpan UiUpdateInterval =
        TimeSpan.FromSeconds(0.25);

    private TimeSpan _nextUiUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RBMKControlPanelComponent, BoundUIOpenedEvent>(
            OnUiOpened);

        SubscribeLocalEvent<RBMKControlPanelComponent, RBMKSetControlRodTargetMessage>(
            OnSetControlRodTarget);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _gameTiming.CurTime;

        if (now < _nextUiUpdate)
            return;

        _nextUiUpdate = now + UiUpdateInterval;

        var query = EntityQueryEnumerator<RBMKControlPanelComponent>();

        while (query.MoveNext(out var uid, out _))
        {
            if (!_ui.IsUiOpen(uid, RBMKControlPanelUiKey.Key))
                continue;

            UpdateUi(uid);
        }
    }

    private void OnUiOpened(
        EntityUid uid,
        RBMKControlPanelComponent component,
        BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(RBMKControlPanelUiKey.Key))
            return;

        UpdateUi(uid);
    }

    private void UpdateUi(EntityUid panel)
    {
        if (!_ui.IsUiOpen(panel, RBMKControlPanelUiKey.Key))
            return;

        var channels = new List<RBMKControlRodChannelUiEntry>();
        var neutronCells = new List<RBMKNeutronCellUiEntry>();

        var hasReactor = _linkSystem.TryGetLinkedReactor(
            panel,
            out var reactor) && reactor != null;

        var grid = default(NetEntity);
        var reactorId = 0;

        if (hasReactor)
        {
            grid = GetNetEntity(reactor!.GridUid);
            reactorId = reactor.Id;

            var occupiedChannels = new HashSet<EntityUid>();

            var rodQuery = EntityQueryEnumerator<
                RBMKControlRodComponent,
                TransformComponent>();

            while (rodQuery.MoveNext(
                    out var rodUid,
                    out _,
                    out var rodTransform))
            {
                var channelUid = rodTransform.ParentUid;

                if (!reactor.Cells.Contains(channelUid))
                    continue;

                if (!HasComp<RBMKControlRodCellComponent>(channelUid))
                    continue;

                occupiedChannels.Add(channelUid);
            }

            foreach (var channelUid in reactor.Cells)
            {
                if (!TryComp<RBMKCellComponent>(
                        channelUid,
                        out var cell))
                    continue;

                if (cell.CellType != RBMKCellType.ControlRodChannel)
                    continue;

                if (!TryComp<RBMKControlRodCellComponent>(
                        channelUid,
                        out var channel))
                    continue;

                channels.Add(new RBMKControlRodChannelUiEntry(
                    GetNetEntity(channelUid),
                    channel.Insertion,
                    channel.TargetInsertion,
                    occupiedChannels.Contains(channelUid)));
            }

            foreach (var entry in reactor.CellsByPosition
                        .OrderBy(entry => entry.Key.X)
                        .ThenBy(entry => entry.Key.Y))
            {
                var position = entry.Key;
                var cellUid = entry.Value;

                if (!TryComp<RBMKCellComponent>(
                        cellUid,
                        out var cell))
                    continue;

                var fastNorth = 0.0;
                var fastSouth = 0.0;
                var fastEast = 0.0;
                var fastWest = 0.0;

                var thermalNorth = 0.0;
                var thermalSouth = 0.0;
                var thermalEast = 0.0;
                var thermalWest = 0.0;

                if (_neutronTransport.TryGetCellState(
                        reactor.GridUid,
                        position,
                        out var neutronState))
                {
                    fastNorth = neutronState.FastNorth;
                    fastSouth = neutronState.FastSouth;
                    fastEast = neutronState.FastEast;
                    fastWest = neutronState.FastWest;

                    thermalNorth = neutronState.ThermalNorth;
                    thermalSouth = neutronState.ThermalSouth;
                    thermalEast = neutronState.ThermalEast;
                    thermalWest = neutronState.ThermalWest;
                }

                neutronCells.Add(new RBMKNeutronCellUiEntry(
                    position,
                    cell.CellType,
                    fastNorth,
                    fastSouth,
                    fastEast,
                    fastWest,
                    thermalNorth,
                    thermalSouth,
                    thermalEast,
                    thermalWest));
            }
        }

        channels = channels
            .OrderBy(channel => channel.Channel.ToString())
            .ToList();

        _ui.SetUiState(
            panel,
            RBMKControlPanelUiKey.Key,
            new RBMKControlPanelBoundUserInterfaceState(
                channels,
                hasReactor,
                grid,
                reactorId,
                neutronCells));
    }

    private void OnSetControlRodTarget(
        EntityUid uid,
        RBMKControlPanelComponent component,
        RBMKSetControlRodTargetMessage message)
    {
        if (!Exists(message.Actor))
            return;

        if (!float.IsFinite(message.TargetInsertion))
            return;

        if (!_linkSystem.TryGetLinkedReactor(uid, out var reactor) ||
            reactor == null)
            return;

        if (!TryGetEntity(message.Channel, out var channelUid) ||
            channelUid == null)
            return;

        var channelEntity = channelUid.Value;

        if (!reactor.Cells.Contains(channelEntity))
            return;

        if (!TryComp<RBMKCellComponent>(
                channelEntity,
                out var cell))
            return;

        if (cell.CellType != RBMKCellType.ControlRodChannel)
            return;

        if (!_rodSystem.SetTargetInsertion(
                channelEntity,
                message.TargetInsertion))
            return;

        UpdateUi(uid);
    }
}