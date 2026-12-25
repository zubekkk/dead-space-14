using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKNeutronInteractionSystem : EntitySystem
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    private RBMKConstructionSystem _construction = default!;

    private readonly List<PendingNeutrons> _pending = new();

    public double FastAbsorbed { get; private set; }

    public double ThermalAbsorbed { get; private set; }

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;

    public RBMKNeutronInteractionResult LastStep { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        _construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
    }

    public RBMKNeutronInteractionResult ProcessStep(
        IEnumerable<KeyValuePair<(EntityUid Grid, Vector2i Position), RBMKNeutronCellState>> cellStates,
        double deltaTime)
    {
        LastStep = default;

        if (!double.IsFinite(deltaTime) || deltaTime <= 0.0)
            return LastStep;

        _pending.Clear();

        var result = new RBMKNeutronInteractionResult();

        foreach (var entry in cellStates)
        {
            var gridUid = entry.Key.Grid;
            var position = entry.Key.Position;
            var state = entry.Value;

            if (!TryFindPhysicalCell(gridUid, position, out var cellUid))
                continue;

            if (!TryComp(cellUid, out RBMKNeutronPropertiesComponent? properties))
                continue;

            ProcessFastNeutrons(state, properties, deltaTime, ref result);
            ProcessThermalNeutrons(state, properties, deltaTime, ref result);
        }

        foreach (var pending in _pending)
        {
            pending.State.AddNeutrons(
                pending.Group,
                pending.Direction,
                pending.Amount);
        }

        LastStep = result;

        FastAbsorbed += result.FastAbsorbed;
        ThermalAbsorbed += result.ThermalAbsorbed;

        return result;
    }

    private void ProcessFastNeutrons(
        RBMKNeutronCellState state,
        RBMKNeutronPropertiesComponent properties,
        double deltaTime,
        ref RBMKNeutronInteractionResult result)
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
            deltaTime,
            ref result);

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.South,
            state.FastSouth,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime,
            ref result);

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.East,
            state.FastEast,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime,
            ref result);

        ProcessFastDirection(
            state,
            RBMKNeutronDirection.West,
            state.FastWest,
            scatteringRate,
            downscatterRate,
            absorptionRate,
            totalRate,
            deltaTime,
            ref result);
    }

    private void ProcessFastDirection(
        RBMKNeutronCellState state,
        RBMKNeutronDirection direction,
        double available,
        double scatteringRate,
        double downscatterRate,
        double absorptionRate,
        double totalRate,
        double deltaTime,
        ref RBMKNeutronInteractionResult result)
    {
        if (!double.IsFinite(available) || available <= 0.0)
            return;

        var probability = 1.0 - Math.Exp(-totalRate * deltaTime);

        if (!double.IsFinite(probability) || probability <= 0.0)
            return;

        var reacted = available * probability;

        if (!double.IsFinite(reacted) || reacted <= 0.0)
            return;

        var taken = state.TakeNeutrons(
            RBMKNeutronGroup.Fast,
            direction,
            reacted);

        if (taken <= 0.0)
            return;

        var scattered = taken * (scatteringRate / totalRate);
        var downscattered = taken * (downscatterRate / totalRate);
        var absorbed = Math.Max(0.0, taken - scattered - downscattered);

        AddIsotropic(state, RBMKNeutronGroup.Fast, scattered);
        AddIsotropic(state, RBMKNeutronGroup.Thermal, downscattered);

        result.AddFastScattered(scattered);
        result.AddFastDownscattered(downscattered);
        result.AddFastAbsorbed(absorbed);
    }

    private void ProcessThermalNeutrons(
        RBMKNeutronCellState state,
        RBMKNeutronPropertiesComponent properties,
        double deltaTime,
        ref RBMKNeutronInteractionResult result)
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
            deltaTime,
            ref result);

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.South,
            state.ThermalSouth,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime,
            ref result);

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.East,
            state.ThermalEast,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime,
            ref result);

        ProcessThermalDirection(
            state,
            RBMKNeutronDirection.West,
            state.ThermalWest,
            scatteringRate,
            absorptionRate,
            totalRate,
            deltaTime,
            ref result);
    }

    private void ProcessThermalDirection(
        RBMKNeutronCellState state,
        RBMKNeutronDirection direction,
        double available,
        double scatteringRate,
        double absorptionRate,
        double totalRate,
        double deltaTime,
        ref RBMKNeutronInteractionResult result)
    {
        if (!double.IsFinite(available) || available <= 0.0)
            return;

        var probability = 1.0 - Math.Exp(-totalRate * deltaTime);

        if (!double.IsFinite(probability) || probability <= 0.0)
            return;

        var reacted = available * probability;

        if (!double.IsFinite(reacted) || reacted <= 0.0)
            return;

        var taken = state.TakeNeutrons(
            RBMKNeutronGroup.Thermal,
            direction,
            reacted);

        if (taken <= 0.0)
            return;

        var scattered = taken * (scatteringRate / totalRate);
        var absorbed = Math.Max(0.0, taken - scattered);

        AddIsotropic(state, RBMKNeutronGroup.Thermal, scattered);

        result.AddThermalScattered(scattered);
        result.AddThermalAbsorbed(absorbed);
    }

    private void AddIsotropic(
        RBMKNeutronCellState state,
        RBMKNeutronGroup group,
        double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
            return;

        var portion = amount / 4.0;

        _pending.Add(new PendingNeutrons(
            state, group, RBMKNeutronDirection.North, portion));

        _pending.Add(new PendingNeutrons(
            state, group, RBMKNeutronDirection.South, portion));

        _pending.Add(new PendingNeutrons(
            state, group, RBMKNeutronDirection.East, portion));

        _pending.Add(new PendingNeutrons(
            state, group, RBMKNeutronDirection.West, portion));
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
