
using System.Globalization;
using System.Linq;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

[AdminCommand(AdminFlags.Debug)]
public sealed class RBMKNeutronSendCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    public string Command => "rbmk_neutron_send";

    public string Description => "Sends neutrons from one RBMK cell to a neighbouring cell.";

    public string Help =>
        "rbmk_neutron_send <reactorId> <x> <y> <direction> <fast|thermal> <amount> <travelTime>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 7)
        {
            shell.WriteLine(Help);
            return;
        }

        if (!int.TryParse(args[0], out var reactorId) ||
            !int.TryParse(args[1], out var x) ||
            !int.TryParse(args[2], out var y))
        {
            shell.WriteLine("[RBMK] Invalid reactor ID or coordinates.");
            return;
        }

        if (!Enum.TryParse<RBMKNeutronDirection>(
                args[3],
                true,
                out var direction) ||
            !Enum.IsDefined(direction))
        {
            shell.WriteLine("[RBMK] Invalid direction. Use North, South, East or West.");
            return;
        }

        RBMKNeutronGroup group;

        switch (args[4].ToLowerInvariant())
        {
            case "fast":
                group = RBMKNeutronGroup.Fast;
                break;
            case "thermal":
                group = RBMKNeutronGroup.Thermal;
                break;
            default:
                shell.WriteLine("[RBMK] Invalid neutron group. Use fast or thermal.");
                return;
        }

        if (!double.TryParse(
                args[5],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var amount) ||
            !double.IsFinite(amount) ||
            amount <= 0.0)
        {
            shell.WriteLine("[RBMK] Invalid neutron amount.");
            return;
        }

        if (!double.TryParse(
                args[6],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var travelTime) ||
            !double.IsFinite(travelTime) ||
            travelTime <= 0.0)
        {
            shell.WriteLine("[RBMK] Invalid travel time.");
            return;
        }

        var construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
        var transport = _entitySystem.GetEntitySystem<RBMKNeutronTransportSystem>();

        var reactor = construction.GetAllReactors()
            .FirstOrDefault(entry => entry.Id == reactorId);

        if (reactor == null)
        {
            shell.WriteLine($"[RBMK] Reactor {reactorId} not found.");
            return;
        }

        var position = new Vector2i(x, y);

        if (!reactor.CellsByPosition.ContainsKey(position))
        {
            shell.WriteLine(
                $"[RBMK] Position ({x}, {y}) is not a physical reactor cell.");
            return;
        }

        var state = transport.GetCellState(reactor.GridUid, position);
        var available = group == RBMKNeutronGroup.Fast
            ? state.FastNeutrons
            : state.ThermalNeutrons;

        if (available < amount)
        {
            shell.WriteLine(
                $"[RBMK] Not enough neutrons. Available: {available}, requested: {amount}.");
            return;
        }

        if (!transport.TrySend(
                reactor.GridUid,
                position,
                direction,
                group,
                amount,
                travelTime))
        {
            shell.WriteLine("[RBMK] Failed to send neutron packet.");
            return;
        }

        shell.WriteLine(
            $"[RBMK] Sent {amount} {group} neutrons from ({x}, {y}) " +
            $"towards {direction}. Travel time: {travelTime}s. " +
            $"Packets in flight: {transport.PacketsInFlight}");
    }
}

