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

    private RBMKConstructionSystem _construction = default!;

    public double SimulationTime => _simulationTime;

    public int PacketsInFlight => _packets.Count;

    public double FastLeakage => _leakage[RBMKNeutronGroup.Fast];

    public double ThermalLeakage => _leakage[RBMKNeutronGroup.Thermal];

    public double TotalLeakage => FastLeakage + ThermalLeakage;

    public override void Initialize()
    {
        base.Initialize();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (frameTime <= 0f)
            return;

        _simulationTime += frameTime;
        ProcessArrivals();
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

    public bool TryAddNeutrons(
        EntityUid gridUid,
        Vector2i position,
        RBMKNeutronGroup group,
        double amount)
    {
        if (amount <= 0.0)
            return false;

        if (!TryFindPhysicalCell(gridUid, position))
            return false;

        GetCellState(gridUid, position).AddNeutrons(group, amount);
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
        if (amount <= 0.0 || travelTime <= 0.0 ||
            double.IsNaN(travelTime) || double.IsInfinity(travelTime))
            return false;

        if (!TryFindPhysicalCell(gridUid, source))
            return false;

        var state = GetCellState(gridUid, source);
        var taken = state.TakeNeutrons(group, amount);

        if (taken <= 0.0)
            return false;

        SchedulePacket(
            gridUid,
            source + direction.ToOffset(),
            direction,
            group,
            taken,
            travelTime);

        return true;
    }

    private void SchedulePacket(
        EntityUid gridUid,
        Vector2i destination,
        RBMKNeutronDirection direction,
        RBMKNeutronGroup group,
        double amount,
        double travelTime)
    {
        var arrivalTime = _simulationTime + travelTime;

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

            if (!packet.GridUid.IsValid())
            {
                AddLeakage(packet.Group, packet.Amount);
                continue;
            }

            if (TryFindPhysicalCell(
                    packet.GridUid,
                    packet.Destination))
            {
                GetCellState(
                    packet.GridUid,
                    packet.Destination)
                    .AddNeutrons(packet.Group, packet.Amount);

                continue;
            }

            if (IsVacuumCell(packet.GridUid, packet.Destination))
            {
                SchedulePacket(
                    packet.GridUid,
                    packet.Destination + packet.Direction.ToOffset(),
                    packet.Direction,
                    packet.Group,
                    packet.Amount,
                    packet.TravelTime);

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
    }
}
