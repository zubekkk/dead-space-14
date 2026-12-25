using System.Linq;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.RBMK;

[AdminCommand(AdminFlags.Debug)]
public sealed class RBMKNeutronDebugCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    public string Command => "rbmk_neutron_debug";

    public string Description => "Controls RBMK neutron transport diagnostics.";

    public string Help => "rbmk_neutron_debug <on|off|status>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var transport = _entitySystem.GetEntitySystem<RBMKNeutronTransportSystem>();
        var construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();

        if (args.Length != 1)
        {
            shell.WriteLine(Help);
            return;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "on":
                transport.SetDebugEnabled(true);
                shell.WriteLine("[RBMK] Neutron diagnostics enabled.");
                break;

            case "off":
                transport.SetDebugEnabled(false);
                shell.WriteLine("[RBMK] Neutron diagnostics disabled.");
                break;

            case "status":
                shell.WriteLine(
                    $"[RBMK] Debug={transport.DebugEnabled} | " +
                    $"SimulationTime={transport.SimulationTime:F3} | " +
                    $"PacketsInFlight={transport.PacketsInFlight} | " +
                    $"Leakage={transport.TotalLeakage:F6}");

                foreach (var reactor in construction.GetAllReactors()
                             .OrderBy(reactor => reactor.Id))
                {
                    shell.WriteLine(
                        $"Reactor={reactor.Id} | Grid={reactor.GridUid}");

                    foreach (var (position, cell) in reactor.CellsByPosition
                                 .OrderBy(entry => entry.Key.X)
                                 .ThenBy(entry => entry.Key.Y))
                    {
                        var state = transport.GetCellState(
                            reactor.GridUid,
                            position);

                        shell.WriteLine(
                            $"  Cell={cell} | Position={position} | " +
                            $"Fast={state.FastNeutrons:F6} | " +
                            $"Thermal={state.ThermalNeutrons:F6} | " +
                            $"Total={state.TotalNeutrons:F6}");
                    }
                }

                foreach (var packet in transport.GetPacketsInFlight()
                             .OrderBy(packet => packet.ArrivalTime))
                {
                    shell.WriteLine(
                        $"Packet | Grid={packet.GridUid} | " +
                        $"Destination={packet.Destination} | " +
                        $"Direction={packet.Direction} | " +
                        $"Group={packet.Group} | Amount={packet.Amount:F6} | " +
                        $"TravelTime={packet.TravelTime:F6} | " +
                        $"ArrivalTime={packet.ArrivalTime:F6}");
                }

                break;

            default:
                shell.WriteLine(Help);
                break;
        }
    }
}