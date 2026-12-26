using Content.Server.Administration;
using Content.Server.EUI;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.RBMK;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class RBMKDebugCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    public string Command => "rbmk_debug";
    public string Description => "Opens the RBMK debug layout.";
    public string Help => "rbmk_debug";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var player = shell.Player;
        if (player == null)
        {
            shell.WriteError("This command can only be run by a player.");
            return;
        }

        _entitySystem.GetEntitySystem<RBMKDebugUiSystem>().OpenFor(player);
    }
}
