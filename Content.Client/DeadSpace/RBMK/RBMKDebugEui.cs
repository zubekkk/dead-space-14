using Content.Client.DeadSpace.RBMK.UI;
using Content.Client.Eui;
using Content.Shared.DeadSpace.RBMK;
using Content.Shared.Eui;
using JetBrains.Annotations;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.RBMK;

[UsedImplicitly]
public sealed class RBMKDebugEui : BaseEui
{
    private readonly RBMKDebugWindow _window;

    public RBMKDebugEui()
    {
        _window = new RBMKDebugWindow(this);
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
    }

    public override void Opened()
    {
        base.Opened();
        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();
        _window.Close();
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        switch (msg)
        {
            case RBMKDebugSnapshotMessage snapshot:
                _window.ApplySnapshot(snapshot.Snapshot);
                break;
            case RBMKDebugExportResultMessage export:
                _window.ApplyExport(export.Text);
                break;
        }
    }

    public void SendSelectReactor(int reactorId)
    {
        SendMessage(new RBMKDebugSelectReactorMessage(reactorId));
    }

    public void SendSelectCell(Vector2i position)
    {
        SendMessage(new RBMKDebugSelectCellMessage(position));
    }

    public void SendRequestSnapshot()
    {
        SendMessage(new RBMKDebugRequestSnapshotMessage());
    }

    public void SendSetPaused(bool paused)
    {
        SendMessage(new RBMKDebugSetPausedMessage(paused));
    }

    public void SendExport()
    {
        SendMessage(new RBMKDebugExportSnapshotMessage());
    }
}
