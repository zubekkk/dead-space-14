
using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKNeutronInteractionSystem : EntitySystem
{
    private const double SimulationStep = 0.1;

    [Dependency] private IEntitySystemManager _entitySystem = default!;

    private RBMKConstructionSystem _construction = default!;
    private RBMKNeutronTransportSystem _transport = default!;

    private readonly List<PendingNeutrons> _pending = new();

    private double _accumulator;

    public double FastAbsorbed { get; private set; }

    public double ThermalAbsorbed { get; private set; }

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;

    public override void Initialize()
    {
        base.Initialize();

        _construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
        _transport = _entitySystem.GetEntitySystem<RBMKNeutronTransportSystem>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (frameTime <= 0f)
            return;

        _accumulator += frameTime;

        while (_accumulator >= SimulationStep)
        {
            ProcessStep(SimulationStep);
            _accumulator -= SimulationStep;
        }
    }

    private void ProcessStep(double deltaTime)
    {
        _pending.Clear();

        foreach (var entry in _transport.GetCellStates())
        {
            var gridUid = entry.Key.Grid;
            var position = entry.Key.Position;
            var state = entry.Value;

            if (!TryFindPhysicalCell(gridUid, position, out var cellUid))
                continue;

            if (!TryComp(cellUid, out RBMKNeutronPropertiesComponent? properties))
                continue;

            ProcessFastNeutrons(state, properties, deltaTime);
            ProcessThermalNeutrons(state, properties, deltaTime);
        }

        foreach (var pending in _pending)
        {
            pending.State.AddNeutrons(
                pending.Group,
                pending.Direction,
                pending.Amount);
        }
    }

    private void ProcessFastNeutrons(
        RBMKNeutronCellState state,
        RBMKNeutronPropertiesComponent properties,
        double deltaTime)
    {
        var scatteringRate = GetRate(properties.FastScatteringRate);
        var downscatterRate = GetRate(properties.FastToThermalRate);
        var absorptionRate = GetRate(properties.FastAbsorptionRate);

        var totalRate = scatteringRate + downscatterRate + absorptionRate;

        if (!double.IsFinite(totalRate) || totalRate <= 0.0)
            return;

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.North,
            state.FastNorth,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime);

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.South,
            state.FastSouth,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime);

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.East,
            state.FastEast,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime);

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.West,
            state.FastWest,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime);
    }

    private void ProcessFastDirection(
        RBMKNeutronCellState state,
        RBMKNeutronDirection direction,
        double available,
        double scatteringRate,
        double downscatterRate,
        double absorptionRate,
        double totalRate,
        double deltaTime)
    {
        if (available <= 0.0)
            return;

        var probability = 1.0 - Math.Exp(-totalRate * deltaTime);
        var reacted = available * probability;

        if (reacted <= 0.0)
            return;

        var taken = state.TakeNeutrons(
            RBMKNeutronGroup.Fast,
            direction,
            reacted);

        if (taken <= 0.0)
            return;

        var scattered = taken * scatteringRate / totalRate;
        var downscattered = taken * downscatterRate / totalRate;
        var absorbed = taken - scattered - downscattered;

        AddIsotropic(
            state,
            RBMKNeutronGroup.Fast,
            scattered);

        AddIsotropic(
            state,
            RBMKNeutronGroup.Thermal,
            downscattered);

        FastAbsorbed += absorbed;
    }

    private void ProcessThermalNeutrons(
        RBMKNeutronCellState state,
        RBMKNeutronPropertiesComponent properties,
        double deltaTime)
    {
        var scatteringRate = GetRate(properties.ThermalScatteringRate);
        var absorptionRate = GetRate(properties.ThermalAbsorptionRate);

        var totalRate = scatteringRate + absorptionRate;

        if (!double.IsFinite(totalRate) || totalRate <= 0.0)
            return;

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.North,
            state.ThermalNorth,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime);

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.South,
            state.ThermalSouth,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime);

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.East,
            state.ThermalEast,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime);

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.West,
            state.ThermalWest,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime);
    }

    private void ProcessThermalDirection(
        RBMKNeutronCellState state,
        RBMKNeutronDirection direction,
        double available,
        double scatteringRate,
        double absorptionRate,
        double totalRate,
        double deltaTime)
    {
        if (available <= 0.0)
            return;

        var probability = 1.0 - Math.Exp(-totalRate * deltaTime);
        var reacted = available * probability;

        if (reacted <= 0.0)
            return;

        var taken = state.TakeNeutrons(
            RBMKNeutronGroup.Thermal,
            direction,
            reacted);

        if (taken <= 0.0)
            return;

        var scattered = taken * scatteringRate / totalRate;
        var absorbed = taken - scattered;

        AddIsotropic(
            state,
            RBMKNeutronGroup.Thermal,
            scattered);

        ThermalAbsorbed += absorbed;
    }

    private void AddIsotropic(
        RBMKNeutronCellState state,
        RBMKNeutronGroup group,
        double amount)
    {
        if (amount <= 0.0)
            return;

        var portion = amount / 4.0;

        _pending.Add(new PendingNeutrons(
            state,
            group,
            RBMKNeutronDirection.North,
            portion));

        _pending.Add(new PendingNeutrons(
            state,
            group,
            RBMKNeutronDirection.South,
            portion));

        _pending.Add(new PendingNeutrons(
            state,
            group,
            RBMKNeutronDirection.East,
            portion));

        _pending.Add(new PendingNeutrons(
            state,
            group,
            RBMKNeutronDirection.West,
            portion));
    }

    private bool TryFindPhysicalCell(
        EntityUid gridUid,
        Vector2i position,
        out EntityUid cellUid)
    {
        foreach (var reactor in _construction.GetReactors(gridUid))
        {
            if (!reactor.CellsByPosition.TryGetValue(position, out cellUid))
                continue;

            return true;
        }

        cellUid = default;
        return false;
    }

    private static double GetRate(double rate)
    {
        return double.IsFinite(rate) && rate > 0.0
            ? rate
            : 0.0;
    }

    private readonly record struct PendingNeutrons(
        RBMKNeutronCellState State,
        RBMKNeutronGroup Group,
        RBMKNeutronDirection Direction,
        double Amount);
}
