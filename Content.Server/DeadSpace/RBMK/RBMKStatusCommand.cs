
using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.DeadSpace.RBMK;
using Robust.Shared.Console;
using System.Linq;

namespace Content.Server.DeadSpace.RBMK;

[AdminCommand(AdminFlags.Debug)]
public sealed partial class RBMKStatusCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;
    [Dependency] private IEntityManager _entityManager = default!;

    public string Command => "rbmk_status";

    public string Description => "Displays information about detected RBMK reactors.";

    public string Help => "rbmk_status";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var system = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
        var reactors = system.GetAllReactors()
            .OrderBy(reactor => reactor.Id)
            .ToArray();

        if (reactors.Length == 0)
        {
            shell.WriteLine("[RBMK] No reactors detected.");
            return;
        }

        shell.WriteLine($"[RBMK] Detected reactors: {reactors.Length}");

        foreach (var reactor in reactors)
        {
            shell.WriteLine(
                $"ID={reactor.Id} | Grid={reactor.GridUid} | " +
                $"Cells={reactor.Cells.Count}");

            foreach (var (position, cell) in reactor.CellsByPosition
                         .OrderBy(entry => entry.Key.X)
                         .ThenBy(entry => entry.Key.Y))
            {
                var cellType = "Unknown";
                if (_entityManager.TryGetComponent<RBMKCellComponent>(cell, out var rbmkCell))
                    cellType = rbmkCell.CellType.ToString();
                shell.WriteLine(
                    $"  Cell={cell} | type={cellType} | Position=({position.X}, {position.Y})");
            }

            shell.WriteLine($"  Vacuum cells={reactor.VacuumCells.Count}");

            foreach (var position in reactor.VacuumCells
                        .OrderBy(pos => pos.X)
                        .ThenBy(pos => pos.Y))
            {
                shell.WriteLine(
                    $"  Cell=Vacuum | Position=({position.X}, {position.Y})");
            }
        }
    }
}
