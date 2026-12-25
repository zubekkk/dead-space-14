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

        if (_linkSystem.TryGetLinkedReactor(panel, out var reactor) &&
            reactor != null)
        {
            var occupiedChannels = new HashSet<EntityUid>();

            var rodQuery = EntityQueryEnumerator<
                RBMKControlRodComponent,
                TransformComponent>();

            while (rodQuery.MoveNext(out var rodUid, out _, out var rodTransform))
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
        }

        channels = channels
            .OrderBy(channel => channel.Channel.ToString())
            .ToList();

        _ui.SetUiState(
            panel,
            RBMKControlPanelUiKey.Key,
            new RBMKControlPanelBoundUserInterfaceState(channels));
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