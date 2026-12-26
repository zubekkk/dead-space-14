using System.Globalization;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;
using System.Linq;

using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

[AdminCommand(AdminFlags.Debug)]
public sealed class RBMKNeutronInjectCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    public string Command => "rbmk_neutron_inject";

    public string Description => "Injects neutrons into an RBMK reactor cell.";

    public string Help =>
        "rbmk_neutron_inject <reactorId> <x> <y> <fast|thermal> <amount>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 5)
        {
            shell.WriteLine(Help);
            return;
        }

        if (!int.TryParse(args[0], out var reactorId) ||
            !int.TryParse(args[1], out var x) ||
            !int.TryParse(args[2], out var y) ||
            !double.TryParse(
                args[4],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var amount) ||
            amount <= 0.0 ||
            double.IsNaN(amount) ||
            double.IsInfinity(amount))
        {
            shell.WriteLine("Invalid arguments.");
            shell.WriteLine(Help);
            return;
        }

        RBMKNeutronGroup group;

        switch (args[3].ToLowerInvariant())
        {
            case "fast":
                group = RBMKNeutronGroup.Fast;
                break;

            case "thermal":
                group = RBMKNeutronGroup.Thermal;
                break;

            default:
                shell.WriteLine("Group must be 'fast' or 'thermal'.");
                return;
        }

        var construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
        var transport = _entitySystem.GetEntitySystem<RBMKNeutronTransportSystem>();

        var reactor = construction.GetAllReactors()
            .FirstOrDefault(entry => entry.Id == reactorId);

        if (reactor == null)
        {
            shell.WriteLine($"Reactor {reactorId} not found.");
            return;
        }

        var position = new Vector2i(x, y);

        if (!reactor.CellsByPosition.ContainsKey(position))
        {
            shell.WriteLine(
                $"Cell ({x}, {y}) does not contain a physical RBMK block.");
            return;
        }

        if (!transport.TryAddNeutrons(
                reactor.GridUid,
                position,
                group,
                amount))
        {
            shell.WriteLine("Failed to inject neutrons.");
            return;
        }

        shell.WriteLine(
            $"Injected {amount:F6} {group} neutrons into " +
            $"Reactor={reactorId}, Cell=({x}, {y}).");
    }
}
