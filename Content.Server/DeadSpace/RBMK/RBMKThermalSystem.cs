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

    private readonly Dictionary<EntityUid, RBMKThermalCellDiagnostics> _cellDiagnostics = new();
    private readonly Dictionary<EntityUid, List<RBMKThermalNeighborTransfer>> _neighborTransfers = new();

    public IReadOnlyDictionary<EntityUid, RBMKThermalCellDiagnostics> CellDiagnostics => _cellDiagnostics;
    public IReadOnlyDictionary<EntityUid, List<RBMKThermalNeighborTransfer>> NeighborTransfers => _neighborTransfers;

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

        _cellDiagnostics.Clear();
        _neighborTransfers.Clear();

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

    private RBMKThermalCellDiagnostics GetDiag(EntityUid uid)
    {
        if (_cellDiagnostics.TryGetValue(uid, out var diag))
            return diag;

        diag = new RBMKThermalCellDiagnostics();
        _cellDiagnostics[uid] = diag;
        return diag;
    }

    private List<RBMKThermalNeighborTransfer> GetNeighborList(EntityUid uid)
    {
        if (_neighborTransfers.TryGetValue(uid, out var list))
            return list;

        list = new List<RBMKThermalNeighborTransfer>(4);
        _neighborTransfers[uid] = list;
        return list;
    }

    private void ApplyFissionHeat(Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)> fuelRods)
    {
        foreach (var (cellUid, fuel) in fuelRods)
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

            // Diagnostic only: attribute fission heat to the fuel channel cell.
            GetDiag(cellUid).HeatFromFission += energy;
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

            // Diagnostic only: positive q means energy went from fuel to channel cell.
            var diag = GetDiag(cellUid);
            if (q >= 0)
                diag.HeatFromFuel += q;
            else
                diag.HeatToChannel += -q;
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

                    var neighborPos = position + offset;
                    var q = ExchangeHeat(thermalA, thermalB, deltaTime);

                    if (Math.Abs(q) <= 0.0)
                        continue;

                    // q > 0 means energy moved from A to B.
                    var diagA = GetDiag(cellUid);
                    var diagB = GetDiag(otherUid);

                    if (q >= 0)
                    {
                        diagA.HeatToNeighbors += q;
                        diagB.HeatFromNeighbors += q;
                    }
                    else
                    {
                        diagA.HeatFromNeighbors += -q;
                        diagB.HeatToNeighbors += -q;
                    }

                    // Record neighbor transfer from the perspective of the selected/iterated cell.
                    // We record for both sides so UI can query either.
                    GetNeighborList(cellUid).Add(new RBMKThermalNeighborTransfer(
                        otherUid,
                        neighborPos,
                        thermalB.Temperature,
                        thermalA.Temperature - thermalB.Temperature,
                        Math.Max(0.0, Math.Min(thermalA.ThermalConductivity, thermalB.ThermalConductivity)),
                        q));

                    // For the other side, invert.
                    // Find other position for completeness.
                    var otherPos = FindPosition(reactor, otherUid, position + offset);
                    GetNeighborList(otherUid).Add(new RBMKThermalNeighborTransfer(
                        cellUid,
                        otherPos,
                        thermalA.Temperature,
                        thermalB.Temperature - thermalA.Temperature,
                        Math.Max(0.0, Math.Min(thermalA.ThermalConductivity, thermalB.ThermalConductivity)),
                        -q));
                }
            }
        }
    }

    private static Vector2i FindPosition(RBMKReactor reactor, EntityUid uid, Vector2i fallback)
    {
        foreach (var (pos, cell) in reactor.CellsByPosition)
        {
            if (cell == uid)
                return pos;
        }

        return fallback;
    }

    private static double ExchangeHeat(RBMKThermalComponent a, RBMKThermalComponent b, double deltaTime)
    {
        var heatCapacityA = Math.Max(0.0, a.HeatCapacity);
        var heatCapacityB = Math.Max(0.0, b.HeatCapacity);
        if (heatCapacityA <= 0.0 || heatCapacityB <= 0.0)
            return 0.0;

        var conductance = Math.Max(0.0, Math.Min(a.ThermalConductivity, b.ThermalConductivity));
        if (conductance <= 0.0)
            return 0.0;

        var deltaT = a.Temperature - b.Temperature;
        if (Math.Abs(deltaT) <= 0.0001)
            return 0.0;

        var q = conductance * deltaT * deltaTime;
        var maxQ = Math.Abs(deltaT) * (heatCapacityA * heatCapacityB) / (heatCapacityA + heatCapacityB);
        q = Math.Clamp(q, -maxQ, maxQ);

        a.Temperature -= q / heatCapacityA;
        b.Temperature += q / heatCapacityB;
        return q;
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

            // Diagnostic only.
            if (q >= 0)
                GetDiag(uid).HeatToSteam += q;
            // If steam is hotter than wall, q is negative (steam heats wall). We don't have a field for it; net balance will reflect.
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
