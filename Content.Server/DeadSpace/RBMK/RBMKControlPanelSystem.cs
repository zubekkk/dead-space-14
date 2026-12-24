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

        var rods = new List<RBMKControlRodUiEntry>();

        if (_linkSystem.TryGetLinkedReactor(panel, out var reactor) &&
            reactor != null)
        {
            var query = EntityQueryEnumerator<
                RBMKControlRodComponent,
                TransformComponent>();

            while (query.MoveNext(out var rodUid, out var rod, out var xform))
            {
                var channelUid = xform.ParentUid;

                if (!reactor.Cells.Contains(channelUid))
                    continue;

                if (!TryComp<RBMKCellComponent>(channelUid, out var channel))
                    continue;

                if (channel.CellType != RBMKCellType.ControlRodChannel)
                    continue;

                rods.Add(new RBMKControlRodUiEntry(
                    GetNetEntity(rodUid),
                    rod.Insertion,
                    rod.TargetInsertion));
            }
        }

        rods = rods
            .OrderBy(rod => rod.Rod.ToString())
            .ToList();

        _ui.SetUiState(
            panel,
            RBMKControlPanelUiKey.Key,
            new RBMKControlPanelBoundUserInterfaceState(rods));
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

        if (!TryGetEntity(message.Rod, out var rodUid) || rodUid == null)
            return;

        var rodEntity = rodUid.Value;

        if (!TryComp<TransformComponent>(rodEntity, out var rodTransform))
            return;

        var channelUid = rodTransform.ParentUid;

        if (!reactor.Cells.Contains(channelUid))
            return;

        if (!TryComp<RBMKCellComponent>(channelUid, out var channel) ||
            channel.CellType != RBMKCellType.ControlRodChannel)
            return;

        if (!HasComp<RBMKControlRodComponent>(rodEntity))
            return;

        _rodSystem.SetTargetInsertion(
            rodEntity,
            Math.Clamp(message.TargetInsertion, 0f, 100f));

        UpdateUi(uid);
    }
}
