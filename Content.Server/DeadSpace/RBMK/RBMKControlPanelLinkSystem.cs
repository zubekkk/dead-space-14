using Content.Server.Tools;
using Content.Shared.DeadSpace.RBMK;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Robust.Shared.Timing;
using System.Linq;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKControlPanelLinkSystem : EntitySystem
{
    [Dependency] private ToolSystem _toolSystem = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private RBMKConstructionSystem _constructionSystem = default!;

    private readonly Dictionary<EntityUid, PendingLink> _pendingLinks = new();

    private static readonly TimeSpan LinkTimeout = TimeSpan.FromSeconds(30);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RBMKControlPanelComponent, AfterInteractUsingEvent>(OnPanelInteractUsing);
        SubscribeLocalEvent<RBMKCellComponent, AfterInteractUsingEvent>(OnCellInteractUsing);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _gameTiming.CurTime;

        foreach (var (user, pending) in _pendingLinks.ToArray())
        {
            if (pending.ExpiresAt <= now ||
                !Exists(user) ||
                !Exists(pending.Panel) ||
                !HasComp<RBMKControlPanelComponent>(pending.Panel))
            {
                _pendingLinks.Remove(user);
            }
        }
    }

    private void OnPanelInteractUsing(
        EntityUid uid,
        RBMKControlPanelComponent component,
        AfterInteractUsingEvent args)
    {
        if (args.Handled ||
            args.Target == null ||
            !args.CanReach ||
            !_toolSystem.HasQuality(
                args.Used,
                SharedToolSystem.PulseQuality))
            return;

        args.Handled = true;

        if (_pendingLinks.TryGetValue(args.User, out var pending) &&
            pending.Panel == uid)
        {
            _pendingLinks.Remove(args.User);

            component.LinkedCell = null;
            Dirty(uid, component);

            _popup.PopupEntity(
                Loc.GetString("rbmk-control-panel-unlinked"),
                uid,
                args.User);

            return;
        }

        _pendingLinks[args.User] = new PendingLink(
            uid,
            _gameTiming.CurTime + LinkTimeout);

        _popup.PopupEntity(
            Loc.GetString("rbmk-control-panel-link-started"),
            uid,
            args.User);
    }

    private void OnCellInteractUsing(
        EntityUid uid,
        RBMKCellComponent component,
        AfterInteractUsingEvent args)
    {
        if (args.Handled ||
            args.Target == null ||
            !args.CanReach ||
            !_toolSystem.HasQuality(
                args.Used,
                SharedToolSystem.PulseQuality))
            return;

        if (!_pendingLinks.TryGetValue(args.User, out var pending))
            return;

        args.Handled = true;

        if (!Exists(pending.Panel) ||
            !TryComp<RBMKControlPanelComponent>(
                pending.Panel,
                out var panel))
        {
            _pendingLinks.Remove(args.User);
            return;
        }

        if (!_constructionSystem.TryGetReactor(uid, out var reactor) ||
            reactor == null)
        {
            _popup.PopupEntity(
                Loc.GetString("rbmk-control-panel-invalid-cell"),
                uid,
                args.User);

            return;
        }

        panel.LinkedCell = uid;
        Dirty(pending.Panel, panel);

        _pendingLinks.Remove(args.User);

        _popup.PopupEntity(
            Loc.GetString("rbmk-control-panel-linked"),
            pending.Panel,
            args.User);
    }

    public bool TryGetLinkedReactor(
        EntityUid panelUid,
        out RBMKReactor? reactor)
    {
        reactor = null;

        if (!TryComp<RBMKControlPanelComponent>(
                panelUid,
                out var panel))
            return false;

        if (panel.LinkedCell is not { } cell ||
            !Exists(cell))
            return false;

        if (!_constructionSystem.TryGetReactor(cell, out reactor) ||
            reactor == null)
        {
            reactor = null;
            return false;
        }

        return true;
    }

    private readonly record struct PendingLink(
        EntityUid Panel,
        TimeSpan ExpiresAt);
}