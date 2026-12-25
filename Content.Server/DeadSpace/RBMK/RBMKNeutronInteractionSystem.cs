
using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKNeutronInteractionSystem : EntitySystem
{
    [Dependency] private IEntitySystemManager _entitySystem = default!;

    private RBMKConstructionSystem _construction = default!;

    public double FastAbsorbed { get; private set; }

    public double ThermalAbsorbed { get; private set; }

    public double TotalAbsorbed => FastAbsorbed + ThermalAbsorbed;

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

        var controlRods = new Dictionary<EntityUid, RBMKControlRodComponent>();

        var rodQuery = EntityQueryEnumerator<
            RBMKControlRodComponent,
            TransformComponent>();

        while (rodQuery.MoveNext(out var rodUid, out var rod, out var transform))
        {
            controlRods[transform.ParentUid] = rod;
        }

        foreach (var (key, state) in cellStates)
        {
            if (!TryGetCell(key.Grid, key.Position, out var cellUid))
                continue;

            if (TryComp<RBMKControlRodCellComponent>(cellUid, out var channel) &&
                controlRods.TryGetValue(cellUid, out var controlRod))
            {
                var insertion = Math.Clamp(channel.Insertion / 100.0, 0.0, 1.0);

                var fastAbsorption = GetCoefficient(
                    controlRod.FastNeutronAbsorption * insertion);

                var thermalAbsorption = GetCoefficient(
                    controlRod.ThermalNeutronAbsorption * insertion);

                FastAbsorbed += ApplyAbsorption(
                    state,
                    RBMKNeutronGroup.Fast,
                    fastAbsorption);

                ThermalAbsorbed += ApplyAbsorption(
                    state,
                    RBMKNeutronGroup.Thermal,
                    thermalAbsorption);
            }

            if (!TryComp(cellUid, out RBMKNeutronPropertiesComponent? properties))
                continue;

            ProcessFastNeutrons(state, properties);
            ProcessThermalNeutrons(state, properties);
        }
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

    private static void ApplyModeration(
        RBMKNeutronCellState state,
        double coefficient)
    {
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
        }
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
