using Content.Client.DeadSpace.RBMK.UI;
using Content.Shared.DeadSpace.RBMK;
using Robust.Client.UserInterface;

namespace Content.Client.DeadSpace.RBMK;

public sealed class RBMKControlPanelBoundUserInterface : BoundUserInterface
{
    private RBMKControlPanelWindow? _window;

    public RBMKControlPanelBoundUserInterface(EntityUid owner, Enum uiKey)
        : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<RBMKControlPanelWindow>();
        _window.OnTargetChanged += OnTargetChanged;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is RBMKControlPanelBoundUserInterfaceState panelState)
            _window?.UpdateState(panelState);
    }

    private void OnTargetChanged(NetEntity channel, float target)
    {
        SendMessage(new RBMKSetControlRodTargetMessage(channel, target));
    }
}