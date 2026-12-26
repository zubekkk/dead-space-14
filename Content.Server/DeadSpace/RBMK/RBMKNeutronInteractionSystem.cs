using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKNeutronInteractionSystem : EntitySystem
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    private RBMKConstructionSystem _construction = default!;

    public const double EnergyPerFission = 20000.0;

    private readonly Dictionary<EntityUid, double> _fissionsByFuel = new();
    private readonly Dictionary<(EntityUid Grid, Vector2i Position), RBMKNeutronCellDiagnostics> _cellDiagnostics = new();

    public double FastAbsorbed { get; private set; }

    public double ThermalAbsorbed { get; private set; }

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;

    public double FissionCountThisStep { get; private set; }

    public double FissionEnergyThisStep => FissionCountThisStep * EnergyPerFission;

    public double ModeratedThisStep { get; private set; }

    public double NeutronsGeneratedThisStep { get; private set; }

    public IReadOnlyDictionary<EntityUid, double> FissionsByFuelThisStep => _fissionsByFuel;

    public IReadOnlyDictionary<(EntityUid Grid, Vector2i Position), RBMKNeutronCellDiagnostics> CellDiagnosticsThisStep => _cellDiagnostics;

    public override void Initialize()
    {
        base.Initialize();

        _construction = _entitySystem.GetEntitySystem<RBMKConstructionSystem>();
    }

    public void ProcessStep(
        IEnumerable<KeyValuePair<(EntityUid Grid, Vector2i Position), RBMKNeutronCellState>> cellStates,
        double deltaTime)
    {
        FastAbsorbed = 0.0;
        ThermalAbsorbed = 0.0;
        FissionCountThisStep = 0.0;
        ModeratedThisStep = 0.0;
        NeutronsGeneratedThisStep = 0.0;
        _fissionsByFuel.Clear();
        _cellDiagnostics.Clear();

        var controlRods = new Dictionary<EntityUid, RBMKControlRodComponent>();
        var fuelRods = new Dictionary<EntityUid, (EntityUid Uid, RBMKFuelRodComponent Component)>();
        var neutronSources = new Dictionary<EntityUid, RBMKNeutronSourceComponent>();

        var rodQuery = EntityQueryEnumerator<
            RBMKControlRodComponent,
            TransformComponent>();

        var sourceQuery = EntityQueryEnumerator<
            RBMKNeutronSourceComponent,
            TransformComponent>();

        while (rodQuery.MoveNext(out var rodUid, out var rod, out var transform))
        {
            controlRods[transform.ParentUid] = rod;
        }

        var fuelQuery = EntityQueryEnumerator<
            RBMKFuelRodComponent,
            TransformComponent>();

        while (fuelQuery.MoveNext(out var fuelUid, out var fuel, out var transform))
        {
            fuelRods[transform.ParentUid] = (fuelUid, fuel);
        }

        while (sourceQuery.MoveNext(out var sourceUid, out var source, out var sourceTransform))
        {
            neutronSources[sourceTransform.ParentUid] = source;
        }

        foreach (var (key, state) in cellStates)
        {
            if (!TryGetCell(key.Grid, key.Position, out var cellUid))
                continue;

            var diag = new RBMKNeutronCellDiagnostics();

            if (neutronSources.TryGetValue(cellUid, out var neutronSource))
            {
                var generation = neutronSource.NeutronsPerSecond * deltaTime;

                if (double.IsFinite(generation) && generation > 0.0)
                {
                    state.AddNeutrons(RBMKNeutronGroup.Fast, generation);
                    diag.Generated += generation;
                    NeutronsGeneratedThisStep += generation;
                }
            }

            if (TryComp<RBMKControlRodCellComponent>(cellUid, out var channel) &&
                controlRods.TryGetValue(cellUid, out var controlRod))
            {
                var insertion = Math.Clamp(channel.Insertion / 100.0, 0.0, 1.0);

                var fastAbsorption = GetCoefficient(controlRod.FastNeutronAbsorption * insertion);
                var thermalAbsorption = GetCoefficient(controlRod.ThermalNeutronAbsorption * insertion);

                var fastAbsorbed = ApplyAbsorption(state, RBMKNeutronGroup.Fast, fastAbsorption);
                var thermalAbsorbed = ApplyAbsorption(state, RBMKNeutronGroup.Thermal, thermalAbsorption);

                FastAbsorbed += fastAbsorbed;
                ThermalAbsorbed += thermalAbsorbed;
                diag.FastAbsorbed += fastAbsorbed;
                diag.ThermalAbsorbed += thermalAbsorbed;
            }

            if (fuelRods.TryGetValue(cellUid, out var fuel))
            {
                var beforeFissions = FissionCountThisStep;
                var beforeFastAbs = FastAbsorbed;
                var beforeThermalAbs = ThermalAbsorbed;
                var beforeGenerated = NeutronsGeneratedThisStep;

                ProcessFuel(state, fuel.Uid, fuel.Component, diag);

                // ProcessFuel updates globals; diag already updated inside.
                _ = beforeFissions;
                _ = beforeFastAbs;
                _ = beforeThermalAbs;
                _ = beforeGenerated;
            }

            if (!TryComp(cellUid, out RBMKNeutronPropertiesComponent? properties))
            {
                _cellDiagnostics[key] = diag;
                continue;
            }

            var fastAbs = ApplyAbsorption(state, RBMKNeutronGroup.Fast, GetCoefficient(properties.FastAbsorption));
            FastAbsorbed += fastAbs;
            diag.FastAbsorbed += fastAbs;

            var moderated = ApplyModeration(state, GetCoefficient(properties.FastModeration));
            diag.Moderated += moderated;
            ModeratedThisStep += moderated;

            ApplyScattering(state, RBMKNeutronGroup.Fast, GetCoefficient(properties.FastScattering));

            var thermalAbs = ApplyAbsorption(state, RBMKNeutronGroup.Thermal, GetCoefficient(properties.ThermalAbsorption));
            ThermalAbsorbed += thermalAbs;
            diag.ThermalAbsorbed += thermalAbs;

            ApplyScattering(state, RBMKNeutronGroup.Thermal, GetCoefficient(properties.ThermalScattering));

            _cellDiagnostics[key] = diag;
        }
    }

    private void ProcessFuel(
        RBMKNeutronCellState state,
        EntityUid fuelUid,
        RBMKFuelRodComponent fuel,
        RBMKNeutronCellDiagnostics diag)
    {
        var absorption = GetCoefficient(fuel.ThermalNeutronAbsorption);
        var consumptionPerFission = fuel.FuelConsumptionPerFission;
        var neutronsPerFission = fuel.NeutronsPerFission;

        if (absorption <= 0.0 ||
            !double.IsFinite(consumptionPerFission) ||
            consumptionPerFission <= 0.0 ||
            !double.IsFinite(neutronsPerFission) ||
            neutronsPerFission <= 0.0)
            return;

        var fissileFuel = GetFissileFuel(fuel);

        if (fissileFuel <= 0.0)
            return;

        var remainingFissions = fissileFuel / consumptionPerFission;
        var fissions = 0.0;

        foreach (var direction in Directions)
        {
            if (remainingFissions <= 0.0)
                break;

            var available = GetAmount(
                state,
                RBMKNeutronGroup.Thermal,
                direction);

            var potentialAbsorption = available * absorption;
            var absorbed = Math.Min(potentialAbsorption, remainingFissions);

            if (absorbed <= 0.0)
                continue;

            var actualAbsorbed = state.TakeNeutrons(
                RBMKNeutronGroup.Thermal,
                direction,
                absorbed);

            if (actualAbsorbed <= 0.0)
                continue;

            var consumedFuel = actualAbsorbed * consumptionPerFission;

            ConsumeFissileFuel(fuel, consumedFuel);

            fuel.FissionProducts += consumedFuel;
            fuel.Burnup += consumedFuel;

            remainingFissions -= actualAbsorbed;
            ThermalAbsorbed += actualAbsorbed;
            diag.ThermalAbsorbed += actualAbsorbed;
            fissions += actualAbsorbed;

            var generated = actualAbsorbed * neutronsPerFission;
            state.AddNeutrons(RBMKNeutronGroup.Fast, generated);
            diag.Generated += generated;
            NeutronsGeneratedThisStep += generated;
        }

        if (fissions <= 0.0)
            return;

        FissionCountThisStep += fissions;
        diag.Fissions += fissions;
        _fissionsByFuel[fuelUid] = _fissionsByFuel.GetValueOrDefault(fuelUid) + fissions;
    }

    private static double GetFissileFuel(RBMKFuelRodComponent fuel)
    {
        return Math.Max(0.0, fuel.U235) +
               Math.Max(0.0, fuel.Pu239);
    }

    private static void ConsumeFissileFuel(
        RBMKFuelRodComponent fuel,
        double amount)
    {
        var u235 = Math.Max(0.0, fuel.U235);
        var pu239 = Math.Max(0.0, fuel.Pu239);
        var total = u235 + pu239;

        if (total <= 0.0 || amount <= 0.0)
            return;

        amount = Math.Min(amount, total);

        var u235Share = u235 / total;
        var pu239Share = pu239 / total;

        fuel.U235 = Math.Max(0.0, fuel.U235 - amount * u235Share);
        fuel.Pu239 = Math.Max(0.0, fuel.Pu239 - amount * pu239Share);
    }

    private void ProcessFastNeutrons(
        RBMKNeutronCellState state,
        RBMKNeutronPropertiesComponent properties)
    {
        FastAbsorbed += ApplyAbsorption(
            state,
            RBMKNeutronGroup.Fast,
            GetCoefficient(properties.FastAbsorption));

        ApplyModeration(
            state,
            GetCoefficient(properties.FastModeration));

        ApplyScattering(
            state,
            RBMKNeutronGroup.Fast,
            GetCoefficient(properties.FastScattering));
    }

    private void ProcessThermalNeutrons(
        RBMKNeutronCellState state,
        RBMKNeutronPropertiesComponent properties)
    {
        ThermalAbsorbed += ApplyAbsorption(
            state,
            RBMKNeutronGroup.Thermal,
            GetCoefficient(properties.ThermalAbsorption));

        ApplyScattering(
            state,
            RBMKNeutronGroup.Thermal,
            GetCoefficient(properties.ThermalScattering));
    }

    private static double ApplyAbsorption(
        RBMKNeutronCellState state,
        RBMKNeutronGroup group,
        double coefficient)
    {
        var absorbed = 0.0;

        foreach (var direction in Directions)
        {
            var amount = GetAmount(state, group, direction);

            absorbed += state.TakeNeutrons(
                group,
                direction,
                amount * coefficient);
        }

        return absorbed;
    }

    private static double ApplyModeration(
        RBMKNeutronCellState state,
        double coefficient)
    {
        var moderated = 0.0;

        foreach (var direction in Directions)
        {
            var amount = state.TakeNeutrons(
                RBMKNeutronGroup.Fast,
                direction,
                GetAmount(state, RBMKNeutronGroup.Fast, direction) * coefficient);

            state.AddNeutrons(
                RBMKNeutronGroup.Thermal,
                direction,
                amount);

            moderated += amount;
        }

        return moderated;
    }

    private static void ApplyScattering(
        RBMKNeutronCellState state,
        RBMKNeutronGroup group,
        double coefficient)
    {
        var scattered = 0.0;

        foreach (var direction in Directions)
        {
            var amount = GetAmount(state, group, direction);

            scattered += state.TakeNeutrons(
                group,
                direction,
                amount * coefficient);
        }

        state.AddNeutrons(group, scattered);
    }

    private bool TryGetCell(
        EntityUid grid,
        Vector2i position,
        out EntityUid cellUid)
    {
        foreach (var reactor in _construction.GetReactors(grid))
        {
            if (reactor.CellsByPosition.TryGetValue(position, out cellUid))
                return true;
        }

        cellUid = default;
        return false;
    }

    private static double GetAmount(
        RBMKNeutronCellState state,
        RBMKNeutronGroup group,
        RBMKNeutronDirection direction)
    {
        return (group, direction) switch
        {
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.North) => state.FastNorth,
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.South) => state.FastSouth,
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.East) => state.FastEast,
            (RBMKNeutronGroup.Fast, RBMKNeutronDirection.West) => state.FastWest,
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.North) => state.ThermalNorth,
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.South) => state.ThermalSouth,
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.East) => state.ThermalEast,
            (RBMKNeutronGroup.Thermal, RBMKNeutronDirection.West) => state.ThermalWest,
            _ => 0.0
        };
    }

    private static double GetCoefficient(double value)
    {
        return double.IsFinite(value)
            ? Math.Clamp(value, 0.0, 1.0)
            : 0.0;
    }

    private static readonly RBMKNeutronDirection[] Directions =
    {
        RBMKNeutronDirection.North,
        RBMKNeutronDirection.South,
        RBMKNeutronDirection.East,
        RBMKNeutronDirection.West
    };
}