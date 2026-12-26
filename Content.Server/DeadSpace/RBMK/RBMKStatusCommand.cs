
using Content.Server.Administration;
using Content.Server.Atmos.EntitySystems;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Administration;
using Content.Shared.Atmos;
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
        var interaction = _entitySystem.GetEntitySystem<RBMKNeutronInteractionSystem>();
        var thermal = _entitySystem.GetEntitySystem<RBMKThermalSystem>();
        var nodeContainer = _entitySystem.GetEntitySystem<NodeContainerSystem>();
        var atmosphere = _entitySystem.GetEntitySystem<AtmosphereSystem>();
        var reactors = system.GetAllReactors()
            .OrderBy(reactor => reactor.Id)
            .ToArray();

        if (reactors.Length == 0)
        {
            shell.WriteLine("[RBMK] No reactors detected.");
            return;
        }

        var fuelRodsByParent = new Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)>();
        var fuelQuery = _entityManager.EntityQueryEnumerator<RBMKFuelRodComponent, TransformComponent>();
        while (fuelQuery.MoveNext(out var fuelUid, out var fuel, out var xform))
        {
            fuelRodsByParent[xform.ParentUid] = (fuelUid, fuel);
        }

        var fuelTempSum = 0.0;
        var fuelTempCount = 0;
        var fuelTempMax = 0.0;
        foreach (var fuel in fuelRodsByParent.Values)
        {
            fuelTempSum += fuel.Component.Temperature;
            fuelTempCount++;
            if (fuel.Component.Temperature > fuelTempMax)
                fuelTempMax = fuel.Component.Temperature;
        }

        var fuelTempAvg = fuelTempCount > 0 ? fuelTempSum / fuelTempCount : 0.0;

        shell.WriteLine($"[RBMK] Detected reactors: {reactors.Length}");
        shell.WriteLine($"[RBMK] FissionCount(last step)={interaction.FissionCountThisStep:F6} | FissionEnergy(last step)={interaction.FissionEnergyThisStep:F2} J");
        shell.WriteLine($"[RBMK] FuelTemperature(avg/max)={fuelTempAvg:F2}/{fuelTempMax:F2} K");
        shell.WriteLine($"[RBMK] TotalThermalEnergy(solid+gas)={thermal.TotalThermalEnergy:F2} J | MaxTemperature={thermal.MaximumTemperature:F2} K | AvgTemperature={thermal.AverageTemperature:F2} K");

        foreach (var reactor in reactors)
        {
            var reactorEnergy = 0.0;
            var reactorTempSum = 0.0;
            var reactorTempCount = 0;
            var reactorMaxTemp = 0.0;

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

                var temp = 0.0;
                if (_entityManager.TryGetComponent<RBMKThermalComponent>(cell, out var thermalComp))
                {
                    temp = thermalComp.Temperature;
                    reactorEnergy += Math.Max(0.0, thermalComp.HeatCapacity) * Math.Max(0.0, thermalComp.Temperature);
                    reactorTempSum += thermalComp.Temperature;
                    reactorTempCount++;
                    if (thermalComp.Temperature > reactorMaxTemp)
                        reactorMaxTemp = thermalComp.Temperature;
                }

                shell.WriteLine(
                    $"  Cell={cell} | type={cellType} | Position=({position.X}, {position.Y}) | Temp={temp:F2} K");

                if (fuelRodsByParent.TryGetValue(cell, out var fuelRod))
                {
                    reactorEnergy += Math.Max(0.0, fuelRod.Component.HeatCapacity) * Math.Max(0.0, fuelRod.Component.Temperature);
                    reactorTempSum += fuelRod.Component.Temperature;
                    reactorTempCount++;
                    if (fuelRod.Component.Temperature > reactorMaxTemp)
                        reactorMaxTemp = fuelRod.Component.Temperature;

                    shell.WriteLine(
                        $"    FuelRod={fuelRod.Uid} | FuelTemperature={fuelRod.Component.Temperature:F2} K | U235={fuelRod.Component.U235:F6} | U238={fuelRod.Component.U238:F6} | Pu239={fuelRod.Component.Pu239:F6} | FissionProducts={fuelRod.Component.FissionProducts:F6} | Burnup={fuelRod.Component.Burnup:F6}");
                }

                if (_entityManager.TryGetComponent<RBMKSteamChannelComponent>(cell, out var steam) &&
                    nodeContainer.TryGetNode(cell, steam.InletName, out PipeNode? inlet))
                {
                    var mix = inlet.Air;
                    var composition = string.Join(", ", mix.Where(g => g.moles > 0f).Select(g => $"{g.gas}={g.moles:F4}"));
                    var gasHeatCapacity = atmosphere.GetHeatCapacity(mix, true);
                    var gasThermalEnergy = gasHeatCapacity > 0f ? atmosphere.GetThermalEnergy(mix, gasHeatCapacity) : 0f;
                    reactorEnergy += gasThermalEnergy;
                    shell.WriteLine(
                        $"    SteamMix: T={mix.Temperature:F2} K | P={mix.Pressure:F2} kPa | TotalMoles={mix.TotalMoles:F4} | Volume={mix.Volume:F2} | GasThermalEnergy={gasThermalEnergy:F2} J | Composition=[{composition}]");
                }
            }

            shell.WriteLine($"  Vacuum cells={reactor.VacuumCells.Count}");
            shell.WriteLine($"  ReactorThermalEnergy(solid+gas)={reactorEnergy:F2} J | ReactorMaxTemperature={reactorMaxTemp:F2} K | ReactorAvgTemperature={(reactorTempCount > 0 ? reactorTempSum / reactorTempCount : 0.0):F2} K");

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
