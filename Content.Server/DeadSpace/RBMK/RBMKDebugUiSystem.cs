using System.Linq;
using System.Text;
using Content.Server.Atmos.EntitySystems;
using Content.Server.EUI;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.DeadSpace.RBMK;
using Content.Shared.Eui;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Maths;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKDebugUiSystem : EntitySystem
{
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private RBMKConstructionSystem _construction = default!;
    [Dependency] private RBMKNeutronTransportSystem _transport = default!;
    [Dependency] private RBMKNeutronInteractionSystem _interaction = default!;
    [Dependency] private RBMKThermalSystem _thermal = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.5);
    private TimeSpan _nextUpdate;
    private readonly HashSet<RBMKDebugEui> _active = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_active.Count == 0)
            return;

        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;

        foreach (var eui in _active.ToArray())
        {
            if (!eui.IsOpen)
            {
                _active.Remove(eui);
                continue;
            }

            eui.PushSnapshot(force: false);
        }
    }

    public RBMKDebugEui OpenFor(ICommonSession session)
    {
        var eui = new RBMKDebugEui(this);
        _eui.OpenEui(eui, session);
        _active.Add(eui);
        eui.PushSnapshot(force: true);
        return eui;
    }

    public void Register(RBMKDebugEui eui) => _active.Add(eui);
    public void Unregister(RBMKDebugEui eui) => _active.Remove(eui);

    public RBMKDebugSnapshot BuildSnapshot(int selectedReactorId, Vector2i? selectedCell, bool paused)
    {
        var reactors = _construction.GetAllReactors().OrderBy(r => r.Id).ToList();
        var summaries = new List<RBMKDebugReactorSummary>(reactors.Count);

        foreach (var reactor in reactors)
        {
            summaries.Add(Summarize(reactor));
        }

        RBMKDebugReactorState? state = null;
        var actualSelected = selectedReactorId;

        RBMKReactor? selected = null;
        if (selectedReactorId != 0)
            selected = reactors.FirstOrDefault(r => r.Id == selectedReactorId);
        selected ??= reactors.FirstOrDefault();

        if (selected != null)
        {
            actualSelected = selected.Id;
            state = BuildReactorState(selected, selectedCell);
        }

        return new RBMKDebugSnapshot(
            _timing.CurTime,
            paused,
            summaries,
            actualSelected,
            selectedCell,
            state);
    }

    private RBMKDebugReactorSummary Summarize(RBMKReactor reactor)
    {
        CountCells(reactor, out var fuel, out var graphite, out var reflectors, out var absorbers, out var controlRods, out var steam, out var sources);
        return new RBMKDebugReactorSummary(
            reactor.Id,
            GetNetEntity(reactor.GridUid),
            reactor.Cells.Count,
            fuel, graphite, reflectors, absorbers, controlRods, steam, sources,
            reactor.VacuumCells.Count);
    }

    private void CountCells(RBMKReactor reactor, out int fuel, out int graphite, out int reflectors, out int absorbers, out int controlRods, out int steam, out int sources)
    {
        fuel = graphite = reflectors = absorbers = controlRods = steam = sources = 0;
        foreach (var uid in reactor.Cells)
        {
            if (!TryComp<RBMKCellComponent>(uid, out var cell))
                continue;

            switch (cell.CellType)
            {
                case RBMKCellType.FuelChannel: fuel++; break;
                case RBMKCellType.Graphite: graphite++; break;
                case RBMKCellType.Reflector: reflectors++; break;
                case RBMKCellType.NeutronAbsorber: absorbers++; break;
                case RBMKCellType.ControlRodChannel: controlRods++; break;
                case RBMKCellType.SteamChannel: steam++; break;
                case RBMKCellType.NeutronSourceChannel: sources++; break;
            }
        }
    }

    private RBMKDebugReactorState BuildReactorState(RBMKReactor reactor, Vector2i? selectedCell)
    {
        CountCells(reactor, out var fuel, out var graphite, out var reflectors, out var absorbers, out var controlRods, out var steamChannels, out var sources);

        var minX = reactor.CellsByPosition.Count > 0 ? reactor.CellsByPosition.Keys.Min(p => p.X) : 0;
        var maxX = reactor.CellsByPosition.Count > 0 ? reactor.CellsByPosition.Keys.Max(p => p.X) : 0;
        var minY = reactor.CellsByPosition.Count > 0 ? reactor.CellsByPosition.Keys.Min(p => p.Y) : 0;
        var maxY = reactor.CellsByPosition.Count > 0 ? reactor.CellsByPosition.Keys.Max(p => p.Y) : 0;

        var cellStates = new List<RBMKDebugCellState>(reactor.CellsByPosition.Count);
        var fuelRodsByParent = new Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)>();
        var fuelQuery = EntityQueryEnumerator<RBMKFuelRodComponent, TransformComponent>();
        while (fuelQuery.MoveNext(out var fuelUid, out var fuelComp, out var xform))
        {
            if (reactor.Cells.Contains(xform.ParentUid))
                fuelRodsByParent[xform.ParentUid] = (fuelUid, fuelComp);
        }

        var rodQuery = EntityQueryEnumerator<RBMKControlRodComponent, TransformComponent>();
        var rodsByParent = new Dictionary<EntityUid, RBMKControlRodComponent>();
        while (rodQuery.MoveNext(out _, out var rod, out var rodXform))
        {
            if (reactor.Cells.Contains(rodXform.ParentUid))
                rodsByParent[rodXform.ParentUid] = rod;
        }

        double totalFlux = 0;
        double maxFlux = 0;
        double fastFlux = 0;
        double thermalFlux = 0;
        double fuelTempSum = 0;
        double fuelTempMax = 0;
        int fuelTempCount = 0;
        double cellTempSum = 0;
        double cellTempMax = 0;
        int cellTempCount = 0;
        double steamTempSum = 0;
        double steamTempMax = 0;
        int steamTempCount = 0;
        double reactorEnergy = 0;

        foreach (var (position, cellUid) in reactor.CellsByPosition.OrderBy(e => e.Key.X).ThenBy(e => e.Key.Y))
        {
            TryComp<RBMKCellComponent>(cellUid, out var cellComp);
            var cellType = cellComp?.CellType ?? RBMKCellType.Structure;

            double fastN = 0, fastS = 0, fastE = 0, fastW = 0, thermN = 0, thermS = 0, thermE = 0, thermW = 0;
            if (_transport.TryGetCellState(reactor.GridUid, position, out var nstate))
            {
                fastN = nstate.FastNorth; fastS = nstate.FastSouth; fastE = nstate.FastEast; fastW = nstate.FastWest;
                thermN = nstate.ThermalNorth; thermS = nstate.ThermalSouth; thermE = nstate.ThermalEast; thermW = nstate.ThermalWest;
            }

            var cellFast = fastN + fastS + fastE + fastW;
            var cellTherm = thermN + thermS + thermE + thermW;
            var cellFlux = cellFast + cellTherm;
            totalFlux += cellFlux;
            fastFlux += cellFast;
            thermalFlux += cellTherm;
            if (cellFlux > maxFlux) maxFlux = cellFlux;

            _interaction.CellDiagnosticsThisStep.TryGetValue((reactor.GridUid, position), out var ndiag);

            double temp = 0;
            double heatCap = 0;
            double thermCond = 0;
            if (TryComp<RBMKThermalComponent>(cellUid, out var thermalComp))
            {
                temp = thermalComp.Temperature;
                heatCap = thermalComp.HeatCapacity;
                thermCond = thermalComp.ThermalConductivity;
                cellTempSum += temp;
                cellTempCount++;
                if (temp > cellTempMax) cellTempMax = temp;
                reactorEnergy += Math.Max(0.0, heatCap) * Math.Max(0.0, temp);
            }

            _thermal.CellDiagnostics.TryGetValue(cellUid, out var tdiag);

            var hasFuel = fuelRodsByParent.TryGetValue(cellUid, out var fuelRod);
            if (hasFuel)
            {
                fuelTempSum += fuelRod.Component.Temperature;
                fuelTempCount++;
                if (fuelRod.Component.Temperature > fuelTempMax) fuelTempMax = fuelRod.Component.Temperature;
                reactorEnergy += Math.Max(0.0, fuelRod.Component.HeatCapacity) * Math.Max(0.0, fuelRod.Component.Temperature);
            }

            var hasRod = rodsByParent.TryGetValue(cellUid, out var rodComp);
            var hasRodChannel = TryComp<RBMKControlRodCellComponent>(cellUid, out var rodChannel);

            var isSteam = TryComp<RBMKSteamChannelComponent>(cellUid, out var steamComp);
            var steamConnected = false;
            double steamTemp = 0;
            double steamPressure = 0;
            double steamMoles = 0;
            double steamVolume = 0;
            double steamWater = 0;
            float steamHeatCap = 0f;
            double steamEnergy = 0;
            double steamHeatTransferred = tdiag?.HeatToSteam ?? 0;

            if (isSteam && steamComp != null && _nodeContainer.TryGetNode(cellUid, steamComp.InletName, out PipeNode? inlet))
            {
                var mix = inlet.Air;
                var isRealMix = !ReferenceEquals(mix, GasMixture.SpaceGas);
                steamConnected = isRealMix && mix.TotalMoles > 0f;
                steamTemp = mix.Temperature;
                steamPressure = mix.Pressure;
                steamMoles = mix.TotalMoles;
                steamVolume = mix.Volume;
                steamWater = mix.GetMoles(Gas.WaterVapor);
                steamHeatCap = _atmosphere.GetHeatCapacity(mix, true);
                steamEnergy = steamHeatCap > 0 ? _atmosphere.GetThermalEnergy(mix, steamHeatCap) : 0;
                if (isRealMix && mix.TotalMoles > 0f)
                {
                    steamTempSum += steamTemp;
                    steamTempCount++;
                    if (steamTemp > steamTempMax) steamTempMax = steamTemp;
                    reactorEnergy += steamEnergy;
                }
            }

            cellStates.Add(new RBMKDebugCellState(
                position,
                cellType,
                fastN, fastS, fastE, fastW,
                thermN, thermS, thermE, thermW,
                ndiag?.FastAbsorbed ?? 0,
                ndiag?.ThermalAbsorbed ?? 0,
                ndiag?.Moderated ?? 0,
                ndiag?.Generated ?? 0,
                ndiag?.Fissions ?? 0,
                temp,
                heatCap,
                thermCond,
                tdiag?.NetBalance ?? 0,
                steamHeatTransferred,
                hasFuel,
                hasRod,
                rodChannel?.Insertion ?? 0,
                rodChannel?.TargetInsertion ?? 0,
                rodChannel?.MovementSpeed ?? 0,
                rodComp?.FastNeutronAbsorption ?? 0,
                rodComp?.ThermalNeutronAbsorption ?? 0,
                isSteam,
                steamConnected,
                steamTemp,
                steamPressure,
                steamMoles,
                steamVolume,
                steamWater,
                steamHeatCap,
                steamEnergy,
                steamHeatTransferred));
        }

        var packets = _transport.GetPacketsInFlight()
            .Where(p => p.GridUid == reactor.GridUid)
            .Select(p => new RBMKDebugPacketState(
                GetNetEntity(p.GridUid),
                p.Destination,
                p.Direction,
                p.Group,
                p.Amount,
                p.ArrivalTime,
                p.TravelTime))
            .ToList();

        var absorbedFast = _interaction.FastAbsorbed;
        var absorbedThermal = _interaction.ThermalAbsorbed;
        var absorbedTotal = _interaction.TotalAbsorbed;
        var moderated = _interaction.ModeratedThisStep;
        var generated = _interaction.NeutronsGeneratedThisStep;
        var fissions = _interaction.FissionCountThisStep;
        var fissionEnergy = _interaction.FissionEnergyThisStep;

        // Reactor-scoped totals for neutron stats: the interaction/transport systems are global,
        // but we can compute per-reactor absorbed/moderated/generated/fissions from per-cell diagnostics.
        double rFastAbs = 0, rThermAbs = 0, rModerated = 0, rGenerated = 0, rFissions = 0;
        foreach (var (position, _) in reactor.CellsByPosition)
        {
            if (_interaction.CellDiagnosticsThisStep.TryGetValue((reactor.GridUid, position), out var d))
            {
                rFastAbs += d.FastAbsorbed;
                rThermAbs += d.ThermalAbsorbed;
                rModerated += d.Moderated;
                rGenerated += d.Generated;
                rFissions += d.Fissions;
            }
        }

        // Leakage is global in transport system; report global leakage (labeled as such in UI is better, but we keep field name).
        var fastLeak = _transport.FastLeakage;
        var thermalLeak = _transport.ThermalLeakage;
        var totalLeak = _transport.TotalLeakage;
        var kEff = (rThermAbs + totalLeak) > 0 ? rGenerated / (rThermAbs + totalLeak) : 0;

        var avgTemp = (fuelTempCount + cellTempCount) > 0 ? (fuelTempSum + cellTempSum) / (fuelTempCount + cellTempCount) : 0;
        var maxTemp = Math.Max(fuelTempMax, cellTempMax);

        var diagnostics = BuildDiagnostics(reactor, cellStates, packets, totalLeak, kEff);

        RBMKDebugSelectedCellDetails? selectedDetails = null;
        if (selectedCell.HasValue && reactor.CellsByPosition.TryGetValue(selectedCell.Value, out var selectedUid))
        {
            selectedDetails = BuildSelectedDetails(reactor, selectedCell.Value, selectedUid, fuelRodsByParent, rodsByParent);
        }

        return new RBMKDebugReactorState(
            reactor.Id,
            GetNetEntity(reactor.GridUid),
            reactor.Cells.Count,
            fuel, graphite, reflectors, absorbers, controlRods, steamChannels, sources,
            reactor.VacuumCells.Count,
            minX, maxX, minY, maxY,
            rFissions * RBMKNeutronInteractionSystem.EnergyPerFission, // thermal power proxy per step (energy/step interval not stored) - shows energy per step
            avgTemp,
            maxTemp,
            reactor.CellsByPosition.Count > 0 ? totalFlux / reactor.CellsByPosition.Count : 0,
            maxFlux,
            fastFlux,
            thermalFlux,
            rFastAbs,
            rThermAbs,
            rFastAbs + rThermAbs,
            rModerated,
            rGenerated,
            rFissions,
            rFissions * RBMKNeutronInteractionSystem.EnergyPerFission,
            reactorEnergy,
            fuelTempCount > 0 ? fuelTempSum / fuelTempCount : 0,
            fuelTempMax,
            cellTempCount > 0 ? cellTempSum / cellTempCount : 0,
            cellTempMax,
            steamTempCount > 0 ? steamTempSum / steamTempCount : 0,
            steamTempMax,
            fastLeak,
            thermalLeak,
            totalLeak,
            kEff,
            _transport.SimulationTime,
            packets.Count,
            cellStates,
            packets,
            diagnostics,
            selectedDetails);
    }
    private RBMKDebugSelectedCellDetails? BuildSelectedDetails(
        RBMKReactor reactor,
        Vector2i position,
        EntityUid cellUid,
        Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)> fuelRodsByParent,
        Dictionary<EntityUid, RBMKControlRodComponent> rodsByParent)
    {
        TryComp<RBMKCellComponent>(cellUid, out var cellComp);
        var cellType = cellComp?.CellType ?? RBMKCellType.Structure;

        RBMKDebugFuelState? fuelState = null;
        if (fuelRodsByParent.TryGetValue(cellUid, out var fuel))
        {
            var f = fuel.Component;
            fuelState = new RBMKDebugFuelState(
                f.U235, f.U238, f.U239, f.Np239, f.Pu239,
                f.FissionProducts, f.Burnup, f.Temperature,
                f.HeatCapacity, f.ThermalConductivity,
                f.ThermalNeutronAbsorption, f.FuelConsumptionPerFission, f.NeutronsPerFission);
        }

        RBMKDebugSteamState? steamState = null;
        if (TryComp<RBMKSteamChannelComponent>(cellUid, out var steam))
        {
            var hasPipe = _nodeContainer.TryGetNode(cellUid, steam.InletName, out PipeNode? inlet);
            GasMixture mix = GasMixture.SpaceGas;
            string? pipeNetId = null;
            bool connected = false;
            if (hasPipe && inlet != null)
            {
                mix = inlet.Air;
                connected = inlet.NodeGroup != null && !ReferenceEquals(mix, GasMixture.SpaceGas);
                pipeNetId = inlet.NodeGroup != null ? $"Net#{inlet.NodeGroup.GetHashCode():X8}" : null;
            }

            // Detect if other steam channels share the same mixture instance.
            var sameMixture = false;
            if (hasPipe && inlet != null)
            {
                foreach (var other in reactor.Cells)
                {
                    if (other == cellUid) continue;
                    if (!TryComp<RBMKSteamChannelComponent>(other, out var otherSteam)) continue;
                    if (_nodeContainer.TryGetNode(other, otherSteam.InletName, out PipeNode? otherInlet) &&
                        ReferenceEquals(otherInlet.Air, inlet.Air))
                    {
                        sameMixture = true;
                        break;
                    }
                }
            }

            var heatCap = _atmosphere.GetHeatCapacity(mix, true);
            var thermalEnergy = heatCap > 0 ? _atmosphere.GetThermalEnergy(mix, heatCap) : 0;
            _thermal.CellDiagnostics.TryGetValue(cellUid, out var tdiag);

            steamState = new RBMKDebugSteamState(
                hasPipe,
                connected,
                steam.InletName,
                pipeNetId,
                sameMixture,
                mix.Temperature,
                mix.Pressure,
                mix.TotalMoles,
                mix.Volume,
                heatCap,
                thermalEnergy,
                mix.GetMoles(Gas.WaterVapor),
                mix.GetMoles(Gas.Nitrogen),
                mix.GetMoles(Gas.Oxygen),
                mix.GetMoles(Gas.CarbonDioxide),
                mix.GetMoles(Gas.Plasma),
                mix.GetMoles(Gas.Tritium),
                tdiag?.HeatToSteam ?? 0,
                steam.Initialized);
        }

        var transfers = new List<RBMKDebugNeighborTransfer>();
        if (_thermal.NeighborTransfers.TryGetValue(cellUid, out var list))
        {
            foreach (var t in list)
            {
                transfers.Add(new RBMKDebugNeighborTransfer(
                    t.NeighborPosition,
                    t.NeighborTemperature,
                    t.DeltaT,
                    t.Conductance,
                    t.EnergyTransferredToNeighbor));
            }
        }

        RBMKDebugControlRodState? controlRod = null;
        if (TryComp<RBMKControlRodCellComponent>(cellUid, out var rodChannel))
        {
            rodsByParent.TryGetValue(cellUid, out var rod);
            controlRod = new RBMKDebugControlRodState(
                rod != null,
                rodChannel.Insertion,
                rodChannel.TargetInsertion,
                rodChannel.MovementSpeed,
                rod?.FastNeutronAbsorption ?? 0,
                rod?.ThermalNeutronAbsorption ?? 0);
        }

        return new RBMKDebugSelectedCellDetails(position, cellType, fuelState, steamState, transfers, controlRod);
    }

    private List<RBMKDebugDiagnostic> BuildDiagnostics(
        RBMKReactor reactor,
        List<RBMKDebugCellState> cells,
        List<RBMKDebugPacketState> packets,
        double totalLeakage,
        double kEff)
    {
        var list = new List<RBMKDebugDiagnostic>();

        foreach (var (pos, uid) in reactor.CellsByPosition)
        {
            if (!TryComp<RBMKCellComponent>(uid, out var cell))
                continue;

            if (cell.CellType == RBMKCellType.SteamChannel)
            {
                if (!TryComp<RBMKSteamChannelComponent>(uid, out var steam) ||
                    !_nodeContainer.TryGetNode(uid, steam.InletName, out PipeNode? inlet))
                {
                    list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error,
                        "Steam channel without PipeNode",
                        $"Steam channel at {pos} has no valid pipe node '{steam?.InletName ?? "pipe"}'.",
                        pos));
                }
                else
                {
                    var mix = inlet.Air;
                    if (ReferenceEquals(mix, GasMixture.SpaceGas))
                    {
                        list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Warning,
                            "Steam channel not connected to gas mix",
                            $"Steam channel at {pos} references SpaceGas (not initialized/connected).",
                            pos));
                    }
                    else
                    {
                        if (mix.TotalMoles <= 0f)
                        {
                            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Warning,
                                "Empty steam mixture",
                                $"Steam channel at {pos} has zero moles.",
                                pos));
                        }
                        if (mix.GetMoles(Gas.WaterVapor) <= 0f)
                        {
                            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Info,
                                "No water vapor",
                                $"Steam channel at {pos} has no WaterVapor.",
                                pos));
                        }
                        if (double.IsNaN(mix.Pressure) || double.IsInfinity(mix.Pressure) || mix.Pressure < 0)
                        {
                            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error,
                                "Invalid pressure",
                                $"Steam channel at {pos} has invalid pressure: {mix.Pressure}.",
                                pos));
                        }
                        if (!TryComp<RBMKSteamChannelComponent>(uid, out var steamComp2) || !steamComp2.Initialized)
                        {
                            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Info,
                                "Steam channel not initialized",
                                $"Steam channel at {pos} has not been initialized with initial mixture yet.",
                                pos));
                        }
                    }
                }
            }

            if (TryComp<RBMKThermalComponent>(uid, out var thermal))
            {
                if (!double.IsFinite(thermal.Temperature) || thermal.Temperature < 0)
                    list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error,
                        "Invalid temperature",
                        $"Cell at {pos} has invalid temperature {thermal.Temperature}.",
                        pos));
                if (!double.IsFinite(thermal.HeatCapacity) || thermal.HeatCapacity < 0)
                    list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error,
                        "Invalid heat capacity",
                        $"Cell at {pos} has invalid heat capacity {thermal.HeatCapacity}.",
                        pos));
            }
        }

        // Use cellStates for fuel rod presence (already computed).
        var fuelChannels = cells.Count(c => c.CellType == RBMKCellType.FuelChannel);
        var fuelRods = cells.Count(c => c.CellType == RBMKCellType.FuelChannel && c.HasFuelRod);
        var emptyFuelChannels = fuelChannels - fuelRods;
        if (fuelChannels == 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Warning, "No fuel channels", "Reactor has no fuel channels.", null));
        if (fuelChannels > 0 && fuelRods == 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Warning, "No fuel rods", "Reactor has fuel channels but no fuel rods inserted.", null));
        if (emptyFuelChannels > 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Info, "Empty fuel channels", $"{emptyFuelChannels} fuel channel(s) have no fuel rod.", null));

        var sources = cells.Count(c => c.CellType == RBMKCellType.NeutronSourceChannel);
        if (sources == 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Info, "No neutron sources", "Reactor has no neutron source channels.", null));

        if (totalLeakage > 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Info, "Neutron leakage detected",
                $"Global leakage counter is {totalLeakage:F6} (includes all reactors).", null));

        if (packets.Count > 500)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Warning, "Many neutrons in flight",
                $"There are {packets.Count} neutron packets in flight for this reactor.", null));

        // Stuck packets heuristic: arrival far behind current sim time is not possible since they are processed;
        // but packets with very old arrival time relative to now indicate queue issues.
        var stuck = packets.Count(p => p.ArrivalTime < _transport.SimulationTime - 1.0);
        if (stuck > 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error, "Stuck neutron packets",
                $"{stuck} packet(s) have arrival time far behind simulation time.", null));

        // Negative/invalid energy sanity
        foreach (var c in cells)
        {
            if (c.HeatCapacity < 0 || !double.IsFinite(c.HeatCapacity))
                list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error, "Invalid heat capacity", $"Cell {c.Position} has invalid heat capacity.", c.Position));
            if (!double.IsFinite(c.Temperature))
                list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Error, "Invalid temperature", $"Cell {c.Position} has invalid temperature.", c.Position));
        }

        if (cells.Count == 0)
            list.Add(new RBMKDebugDiagnostic(RBMKDebugDiagnosticLevel.Warning, "No cells", "Selected reactor has no cells.", null));

        return list
            .OrderByDescending(d => d.Level)
            .ThenBy(d => d.Position?.X ?? int.MinValue)
            .ThenBy(d => d.Position?.Y ?? int.MinValue)
            .Take(200)
            .ToList();
    }

    public string BuildExportText(RBMKDebugSnapshot snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine("RBMK Debug Snapshot");
        sb.AppendLine($"Time: {snapshot.Timestamp}");
        sb.AppendLine($"Selected reactor: {snapshot.SelectedReactorId}");
        if (snapshot.Reactor == null)
        {
            sb.AppendLine("No reactor selected.");
            return sb.ToString();
        }

        var r = snapshot.Reactor;
        sb.AppendLine($"Grid: {r.Grid} Cells: {r.CellCount} Bounds: ({r.MinX},{r.MinY})-({r.MaxX},{r.MaxY})");
        sb.AppendLine($"Power(step): {r.ThermalPower:F2} J  Fissions: {r.FissionCount:F4}  k-eff(est): {r.KEffEstimate:F4}");
        sb.AppendLine($"Flux fast/thermal/total: {r.FastFlux:F4}/{r.ThermalFlux:F4}/{(r.FastFlux + r.ThermalFlux):F4}");
        sb.AppendLine($"Absorbed fast/thermal: {r.FastAbsorbed:F4}/{r.ThermalAbsorbed:F4} Moderated: {r.ModeratedNeutrons:F4} Generated: {r.NeutronsGenerated:F4}");
        sb.AppendLine($"Leakage fast/thermal/total: {r.FastLeakage:F4}/{r.ThermalLeakage:F4}/{r.TotalLeakage:F4} Packets: {r.PacketsInFlight}");
        sb.AppendLine($"Temp avg/max: {r.AverageTemperature:F2}/{r.MaximumTemperature:F2} K  Fuel avg/max: {r.FuelTemperatureAverage:F2}/{r.FuelTemperatureMaximum:F2} K");
        sb.AppendLine($"Steam avg/max: {r.SteamTemperatureAverage:F2}/{r.SteamTemperatureMaximum:F2} K  TotalThermalEnergy: {r.TotalThermalEnergy:F2} J");
        sb.AppendLine("Cells:");
        foreach (var c in r.Cells)
        {
            sb.AppendLine($"  {c.Position} {c.CellType} T={c.Temperature:F2}K Fast(N/S/E/W)={c.FastNorth:F3}/{c.FastSouth:F3}/{c.FastEast:F3}/{c.FastWest:F3} Therm={c.ThermalNorth:F3}/{c.ThermalSouth:F3}/{c.ThermalEast:F3}/{c.ThermalWest:F3} AbsF/T={c.FastAbsorbed:F4}/{c.ThermalAbsorbed:F4} Mod={c.Moderated:F4} Gen={c.Generated:F4} Fis={c.Fissions:F4}");
        }
        sb.AppendLine("Diagnostics:");
        foreach (var d in r.Diagnostics)
        {
            sb.AppendLine($"  [{d.Level}] {d.Title} {(d.Position.HasValue ? d.Position.Value.ToString() : "")} - {d.Description}");
        }
        return sb.ToString();
    }
}

public sealed class RBMKDebugEui : BaseEui
{
    private readonly RBMKDebugUiSystem _system;
    private int _selectedReactorId;
    private Vector2i? _selectedCell;
    private bool _paused;
    public bool IsOpen { get; private set; }

    public RBMKDebugEui(RBMKDebugUiSystem system)
    {
        _system = system;
    }

    public override void Opened()
    {
        base.Opened();
        IsOpen = true;
        _system.Register(this);
    }

    public override void Closed()
    {
        base.Closed();
        IsOpen = false;
        _system.Unregister(this);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        switch (msg)
        {
            case RBMKDebugSelectReactorMessage select:
                _selectedReactorId = select.ReactorId;
                _selectedCell = null;
                PushSnapshot(force: true);
                break;
            case RBMKDebugSelectCellMessage cell:
                _selectedCell = cell.Clear ? null : cell.Position;
                PushSnapshot(force: true);
                break;
            case RBMKDebugSetPausedMessage pause:
                _paused = pause.Paused;
                PushSnapshot(force: true);
                break;
            case RBMKDebugRequestSnapshotMessage:
                PushSnapshot(force: true);
                break;
            case RBMKDebugExportSnapshotMessage:
                var snapshot = _system.BuildSnapshot(_selectedReactorId, _selectedCell, _paused);
                SendMessage(new RBMKDebugExportResultMessage(_system.BuildExportText(snapshot)));
                break;
        }
    }

    public void PushSnapshot(bool force)
    {
        if (_paused && !force)
            return;

        var snapshot = _system.BuildSnapshot(_selectedReactorId, _selectedCell, _paused);
        _selectedReactorId = snapshot.SelectedReactorId;
        SendMessage(new RBMKDebugSnapshotMessage(snapshot));
    }
}
