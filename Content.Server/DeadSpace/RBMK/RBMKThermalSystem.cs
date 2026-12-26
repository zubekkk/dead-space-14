using Content.Server.Atmos.EntitySystems;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKThermalSystem : EntitySystem
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;

    private RBMKConstructionSystem _construction = default!;
    private RBMKNeutronInteractionSystem _interaction = default!;

    public double TotalThermalEnergy { get; private set; }
    public double MaximumTemperature { get; private set; }
    public double AverageTemperature { get; private set; }

    private static readonly Vector2i[] Neighbours =
    {
        new(0, 1),
        new(0, -1),
        new(1, 0),
        new(-1, 0),
    };

    public override void Initialize()
    {
        base.Initialize();
        _construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
        _interaction = _entitySystem.GetEntitySystem<RBMKNeutronInteractionSystem>();
    }

    public void ProcessStep(double deltaTime)
    {
        if (deltaTime <= 0.0)
            return;

        var fuelRods = new Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)>();
        var fuelQuery = EntityQueryEnumerator<RBMKFuelRodComponent, TransformComponent>();

        while (fuelQuery.MoveNext(out var fuelUid, out var fuel, out var transform))
        {
            if (!TryComp<RBMKCellComponent>(transform.ParentUid, out var cell) || cell.CellType != RBMKCellType.FuelChannel)
                continue;

            fuelRods[transform.ParentUid] = (fuelUid, fuel);
        }

        ApplyFissionHeat(fuelRods);
        ApplyFuelToChannelExchange(fuelRods, deltaTime);
        ApplyCellHeatExchange(deltaTime);
        ApplySteamChannelHeatTransfer(deltaTime);
        UpdateDiagnostics(fuelRods);
    }

    private void ApplyFissionHeat(Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)> fuelRods)
    {
        foreach (var fuel in fuelRods.Values)
        {
            if (!_interaction.FissionsByFuelThisStep.TryGetValue(fuel.Uid, out var fissions) || fissions <= 0.0)
                continue;

            var heatCapacity = Math.Max(0.0, fuel.Component.HeatCapacity);
            if (heatCapacity <= 0.0)
                continue;

            var energy = fissions * RBMKNeutronInteractionSystem.EnergyPerFission;
            if (!double.IsFinite(energy) || energy <= 0.0)
                continue;

            var temperature = fuel.Component.Temperature + energy / heatCapacity;
            fuel.Component.Temperature = double.IsFinite(temperature) ? Math.Max(0.0, temperature) : fuel.Component.Temperature;
        }
    }

    private void ApplyFuelToChannelExchange(
        Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)> fuelRods,
        double deltaTime)
    {
        foreach (var (cellUid, fuel) in fuelRods)
        {
            if (!TryComp<RBMKThermalComponent>(cellUid, out var channelThermal))
                continue;

            var fuelHeatCapacity = Math.Max(0.0, fuel.Component.HeatCapacity);
            var channelHeatCapacity = Math.Max(0.0, channelThermal.HeatCapacity);
            if (fuelHeatCapacity <= 0.0 || channelHeatCapacity <= 0.0)
                continue;

            var conductance = Math.Max(0.0, Math.Min(fuel.Component.ThermalConductivity, channelThermal.ThermalConductivity));
            if (conductance <= 0.0)
                continue;

            var deltaT = fuel.Component.Temperature - channelThermal.Temperature;
            if (Math.Abs(deltaT) <= 0.0001)
                continue;

            var q = conductance * deltaT * deltaTime;
            var maxQ = Math.Abs(deltaT) * (fuelHeatCapacity * channelHeatCapacity) / (fuelHeatCapacity + channelHeatCapacity);
            q = Math.Clamp(q, -maxQ, maxQ);

            fuel.Component.Temperature -= q / fuelHeatCapacity;
            channelThermal.Temperature += q / channelHeatCapacity;
        }
    }

    private void ApplyCellHeatExchange(double deltaTime)
    {
        foreach (var reactor in _construction.GetAllReactors())
        {
            var processedPairs = new HashSet<(EntityUid, EntityUid)>();

            foreach (var (position, cellUid) in reactor.CellsByPosition)
            {
                if (!TryComp<RBMKThermalComponent>(cellUid, out var thermalA))
                    continue;

                foreach (var offset in Neighbours)
                {
                    if (!reactor.CellsByPosition.TryGetValue(position + offset, out var otherUid))
                        continue;

                    if (otherUid == cellUid)
                        continue;

                    var pair = cellUid.Id < otherUid.Id ? (cellUid, otherUid) : (otherUid, cellUid);
                    if (!processedPairs.Add(pair))
                        continue;

                    if (!TryComp<RBMKThermalComponent>(otherUid, out var thermalB))
                        continue;

                    ExchangeHeat(thermalA, thermalB, deltaTime);
                }
            }
        }
    }

    private static void ExchangeHeat(RBMKThermalComponent a, RBMKThermalComponent b, double deltaTime)
    {
        var heatCapacityA = Math.Max(0.0, a.HeatCapacity);
        var heatCapacityB = Math.Max(0.0, b.HeatCapacity);
        if (heatCapacityA <= 0.0 || heatCapacityB <= 0.0)
            return;

        var conductance = Math.Max(0.0, Math.Min(a.ThermalConductivity, b.ThermalConductivity));
        if (conductance <= 0.0)
            return;

        var deltaT = a.Temperature - b.Temperature;
        if (Math.Abs(deltaT) <= 0.0001)
            return;

        var q = conductance * deltaT * deltaTime;
        var maxQ = Math.Abs(deltaT) * (heatCapacityA * heatCapacityB) / (heatCapacityA + heatCapacityB);
        q = Math.Clamp(q, -maxQ, maxQ);

        a.Temperature -= q / heatCapacityA;
        b.Temperature += q / heatCapacityB;
    }

    private void ApplySteamChannelHeatTransfer(double deltaTime)
    {
        var query = EntityQueryEnumerator<RBMKCellComponent, RBMKThermalComponent, RBMKSteamChannelComponent>();

        while (query.MoveNext(out var uid, out var cell, out var thermal, out var steam))
        {
            if (cell.CellType != RBMKCellType.SteamChannel)
                continue;

            if (!_nodeContainer.TryGetNode(uid, steam.InletName, out PipeNode? inlet))
                continue;

            var mixture = inlet.Air;
            if (ReferenceEquals(mixture, GasMixture.SpaceGas))
                continue;

            if (mixture.TotalMoles <= 0.0f)
                continue;

            var gasHeatCapacity = _atmosphereSystem.GetHeatCapacity(mixture, true);
            var wallHeatCapacity = Math.Max(0.0, thermal.HeatCapacity);
            if (gasHeatCapacity <= 0.0f || wallHeatCapacity <= 0.0)
                continue;

            var deltaT = thermal.Temperature - mixture.Temperature;
            if (Math.Abs(deltaT) <= 0.0001)
                continue;

            var conductance = Math.Max(0.0, steam.HeatTransferCoefficient);
            if (conductance <= 0.0)
                continue;

            var q = conductance * deltaT * deltaTime;
            var maxQ = Math.Abs(deltaT) * (wallHeatCapacity * gasHeatCapacity) / (wallHeatCapacity + gasHeatCapacity);
            q = Math.Clamp(q, -maxQ, maxQ);

            thermal.Temperature -= q / wallHeatCapacity;
            _atmosphereSystem.AddHeat(mixture, (float) q);
        }
    }

    private void UpdateDiagnostics(Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)> fuelRods)
    {
        var totalEnergy = 0.0;
        var totalTemperature = 0.0;
        var count = 0;
        var maxTemperature = 0.0;

        foreach (var fuel in fuelRods.Values)
        {
            var heatCapacity = Math.Max(0.0, fuel.Component.HeatCapacity);
            var temperature = Math.Max(0.0, fuel.Component.Temperature);
            totalEnergy += heatCapacity * temperature;
            totalTemperature += temperature;
            count++;
            if (temperature > maxTemperature)
                maxTemperature = temperature;
        }

        var query = EntityQueryEnumerator<RBMKCellComponent, RBMKThermalComponent>();
        while (query.MoveNext(out var uid, out var cell, out var thermal))
        {
            var heatCapacity = Math.Max(0.0, thermal.HeatCapacity);
            var temperature = Math.Max(0.0, thermal.Temperature);
            totalEnergy += heatCapacity * temperature;
            totalTemperature += temperature;
            count++;
            if (temperature > maxTemperature)
                maxTemperature = temperature;

            if (cell.CellType != RBMKCellType.SteamChannel)
                continue;

            if (!TryComp<RBMKSteamChannelComponent>(uid, out var steam))
                continue;

            if (!_nodeContainer.TryGetNode(uid, steam.InletName, out PipeNode? inlet))
                continue;

            var mixture = inlet.Air;
            if (ReferenceEquals(mixture, GasMixture.SpaceGas) || mixture.TotalMoles <= 0f)
                continue;

            var gasHeatCapacity = _atmosphereSystem.GetHeatCapacity(mixture, true);
            if (gasHeatCapacity <= 0f)
                continue;

            totalEnergy += _atmosphereSystem.GetThermalEnergy(mixture, gasHeatCapacity);
        }

        TotalThermalEnergy = totalEnergy;
        MaximumTemperature = maxTemperature;
        AverageTemperature = count > 0 ? totalTemperature / count : 0.0;
    }
}
