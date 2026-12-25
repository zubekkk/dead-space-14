using System.Linq;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKNeutronTransportSystem : EntitySystem
{
    private readonly PriorityQueue<RBMKNeutronPacket, double> _packets = new();

    private readonly Dictionary<(EntityUid Grid, Vector2i Position), RBMKNeutronCellState>
        _cellStates = new();

    private readonly Dictionary<RBMKNeutronGroup, double> _leakage = new()
    {
        [RBMKNeutronGroup.Fast] = 0.0,
        [RBMKNeutronGroup.Thermal] = 0.0
    };

    private double _simulationTime;

    [Dependency] private IEntitySystemManager _entitySystem = default!;
    private RBMKConstructionSystem _construction = default!;

    public double SimulationTime => _simulationTime;

    public int PacketsInFlight => _packets.Count;

    public double FastLeakage => _leakage[RBMKNeutronGroup.Fast];

    public double ThermalLeakage => _leakage[RBMKNeutronGroup.Thermal];

    public double TotalLeakage => FastLeakage + ThermalLeakage;

    public bool DebugEnabled { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        _construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (frameTime <= 0f)
            return;

        _simulationTime += frameTime;

        ProcessArrivals();
    }

    public void SetDebugEnabled(bool enabled)
    {
        DebugEnabled = enabled;
    }

    public IEnumerable<KeyValuePair<(EntityUid Grid, Vector2i Position), RBMKNeutronCellState>>
        GetCellStates()
    {
        return _cellStates;
    }

    public IEnumerable<RBMKNeutronPacket> GetPacketsInFlight()
    {
        return _packets.UnorderedItems.Select(entry => entry.Element);
    }

    public RBMKNeutronCellState GetCellState(
        EntityUid gridUid,
        Vector2i position)
    {
        var key = (gridUid, position);

        if (!_cellStates.TryGetValue(key, out var state))
        {
            state = new RBMKNeutronCellState();
            _cellStates.Add(key, state);
        }

        return state;
    }

    public bool TryGetCellState(
        EntityUid gridUid,
        Vector2i position,
        out RBMKNeutronCellState state)
    {
        return _cellStates.TryGetValue((gridUid, position), out state!);
    }

    public bool TryAddNeutrons(
        EntityUid gridUid,
        Vector2i position,
        RBMKNeutronGroup group,
        double amount)
    {
        if (amount <= 0.0 ||
            double.IsNaN(amount) ||
            double.IsInfinity(amount))
            return false;

        if (!TryFindPhysicalCell(gridUid, position))
            return false;

        GetCellState(gridUid, position).AddNeutrons(group, amount);

        DebugLog(
            $"Injected {amount:F6} {group} neutrons into " +
            $"Grid={gridUid}, Cell={position}");

        return true;
    }

    public bool TrySend(
        EntityUid gridUid,
        Vector2i source,
        RBMKNeutronDirection direction,
        RBMKNeutronGroup group,
        double amount,
        double travelTime)
    {
        if (!double.IsFinite(amount) ||
            !double.IsFinite(travelTime) ||
            amount <= 0.0 ||
            travelTime <= 0.0 ||
            !Enum.IsDefined(direction) ||
            !Enum.IsDefined(group))
        {
            return false;
        }

        if (!TryFindPhysicalCell(gridUid, source))
            return false;

        var state = GetCellState(gridUid, source);
        var taken = state.TakeNeutrons(group, amount);

        if (taken <= 0.0)
            return false;

        var destination = source + direction.ToOffset();

        SchedulePacket(
            gridUid,
            destination,
            direction,
            group,
            taken,
            travelTime,
            _simulationTime);

        DebugLog(
            $"Sent {taken:F6} {group} neutrons: Grid={gridUid}, " +
            $"Source={source}, Destination={destination}, " +
            $"Direction={direction}, TravelTime={travelTime:F6}, " +
            $"ArrivalTime={_simulationTime + travelTime:F6}");

        return true;
    }

    private void SchedulePacket(
        EntityUid gridUid,
        Vector2i destination,
        RBMKNeutronDirection direction,
        RBMKNeutronGroup group,
        double amount,
        double travelTime,
        double departureTime)
    {
        var arrivalTime = departureTime + travelTime;

        var packet = new RBMKNeutronPacket(
            gridUid,
            destination,
            direction,
            group,
            amount,
            arrivalTime,
            travelTime);

        _packets.Enqueue(packet, arrivalTime);
    }

    private void ProcessArrivals()
    {
        while (_packets.TryPeek(out _, out var arrivalTime) &&
               arrivalTime <= _simulationTime)
        {
            var packet = _packets.Dequeue();

            DebugLog(
                $"Packet arrived: Grid={packet.GridUid}, " +
                $"Destination={packet.Destination}, " +
                $"Direction={packet.Direction}, Group={packet.Group}, " +
                $"Amount={packet.Amount:F6}, " +
                $"ArrivalTime={packet.ArrivalTime:F6}");

            if (TryFindPhysicalCell(
                    packet.GridUid,
                    packet.Destination))
            {
                GetCellState(
                    packet.GridUid,
                    packet.Destination)
                    .AddNeutrons(
                        packet.Group,
                        packet.Direction,
                        packet.Amount);

                continue;
            }

            if (IsVacuumCell(packet.GridUid, packet.Destination))
            {
                var nextPosition =
                    packet.Destination + packet.Direction.ToOffset();

                DebugLog(
                    $"Vacuum transit: Grid={packet.GridUid}, " +
                    $"Cell={packet.Destination}, " +
                    $"Next={nextPosition}, Direction={packet.Direction}, " +
                    $"Group={packet.Group}, Amount={packet.Amount:F6}");

                SchedulePacket(
                    packet.GridUid,
                    nextPosition,
                    packet.Direction,
                    packet.Group,
                    packet.Amount,
                    packet.TravelTime,
                    packet.ArrivalTime);

                continue;
            }

            AddLeakage(packet.Group, packet.Amount);
        }
    }

    private bool TryFindPhysicalCell(
        EntityUid gridUid,
        Vector2i position)
    {
        foreach (var reactor in _construction.GetReactors(gridUid))
        {
            if (reactor.CellsByPosition.ContainsKey(position))
                return true;
        }

        return false;
    }

    private bool IsVacuumCell(
        EntityUid gridUid,
        Vector2i position)
    {
        foreach (var reactor in _construction.GetReactors(gridUid))
        {
            if (reactor.VacuumCells.Contains(position))
                return true;
        }

        return false;
    }

    private void AddLeakage(
        RBMKNeutronGroup group,
        double amount)
    {
        _leakage[group] += amount;

        DebugLog(
            $"Neutron leakage: Group={group}, " +
            $"Amount={amount:F6}, TotalLeakage={_leakage[group]:F6}");
    }

    private void DebugLog(string message)
    {
        if (!DebugEnabled)
            return;

        Log.Info($"[RBMK Neutrons] {message}");
    }
}