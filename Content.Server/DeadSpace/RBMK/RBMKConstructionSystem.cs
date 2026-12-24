
using System.Linq;
using Content.Shared.DeadSpace.RBMK;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.Server.DeadSpace.RBMK;

public sealed partial class RBMKConstructionSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _mapSystem = default!;

    private readonly Dictionary<EntityUid, List<RBMKReactor>> _reactorsByGrid = new();
    private readonly Dictionary<EntityUid, RBMKReactor> _cellToReactor = new();

    private readonly HashSet<EntityUid> _dirtyGrids = new();

    private bool _fullRebuildPending = true;
    private int _nextReactorId = 1;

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

        SubscribeLocalEvent<RBMKCellComponent, ComponentStartup>(OnCellStartup);
        SubscribeLocalEvent<RBMKCellComponent, ComponentShutdown>(OnCellShutdown);
        SubscribeLocalEvent<RBMKCellComponent, MoveEvent>(OnCellMove);

        SubscribeLocalEvent<GridSplitEvent>(OnGridSplit);
    }

    private void OnCellStartup(
        Entity<RBMKCellComponent> ent,
        ref ComponentStartup args)
    {
        _fullRebuildPending = true;
    }

    private void OnCellShutdown(
        Entity<RBMKCellComponent> ent,
        ref ComponentShutdown args)
    {
        _fullRebuildPending = true;
    }

    private void OnCellMove(
        Entity<RBMKCellComponent> ent,
        ref MoveEvent args)
    {
        MarkGridDirty(args.OldPosition.EntityId);
        MarkGridDirty(args.Component.GridUid);
    }

    private void OnGridSplit(ref GridSplitEvent args)
    {
        _fullRebuildPending = true;
    }

    private void MarkGridDirty(EntityUid? gridUid)
    {
        if (gridUid is not { } uid || !uid.IsValid())
            return;

        _dirtyGrids.Add(uid);
    }

    private bool TryGetCellGrid(
        TransformComponent xform,
        out EntityUid gridUid)
    {
        gridUid = default;

        if (!xform.Anchored || xform.GridUid is not { } grid)
            return false;

        if (!HasComp<MapGridComponent>(grid))
            return false;

        gridUid = grid;
        return true;
    }

    public override void Update(float frameTime)
    {
        if (_fullRebuildPending)
        {
            foreach (var gridUid in _reactorsByGrid.Keys)
                _dirtyGrids.Add(gridUid);

            var query = EntityQueryEnumerator<RBMKCellComponent, TransformComponent>();

            while (query.MoveNext(out var uid, out var cell, out var xform))
            {
                if (TryGetCellGrid(xform, out var gridUid))
                    _dirtyGrids.Add(gridUid);
            }

            _fullRebuildPending = false;
        }

        if (_dirtyGrids.Count == 0)
            return;

        var grids = _dirtyGrids.ToArray();
        _dirtyGrids.Clear();

        foreach (var gridUid in grids)
            RebuildGrid(gridUid);
    }

    private void RebuildGrid(EntityUid gridUid)
    {
        if (!TryComp(gridUid, out MapGridComponent? grid))
        {
            RemoveGrid(gridUid);
            return;
        }

        var cellsByPosition = new Dictionary<Vector2i, EntityUid>();
        var duplicatePositions = new HashSet<Vector2i>();

        var query = EntityQueryEnumerator<RBMKCellComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var cell, out var xform))
        {
            if (xform.GridUid != gridUid || !xform.Anchored)
                continue;

            var position = _mapSystem.LocalToTile(
                gridUid,
                grid,
                xform.Coordinates);

            // На одной позиции не может находиться два блока РБМК.
            if (cellsByPosition.ContainsKey(position))
            {
                cellsByPosition.Remove(position);
                duplicatePositions.Add(position);
                continue;
            }

            if (duplicatePositions.Contains(position))
                continue;

            cellsByPosition.Add(position, uid);
        }

        foreach (var position in duplicatePositions)
        {
            Log.Error(
                $"RBMK: Multiple cells occupy grid {gridUid}, tile {position}. " +
                "Cells at this position were excluded from construction.");
        }

        var groups = BuildConnectedGroups(cellsByPosition);

        UpdateReactors(gridUid, groups);
    }

    private static List<CellGroup> BuildConnectedGroups(
        Dictionary<Vector2i, EntityUid> cells)
    {
        var groups = new List<CellGroup>();
        var unvisited = new HashSet<Vector2i>(cells.Keys);

        while (unvisited.Count > 0)
        {
            var start = unvisited
                .OrderBy(pos => pos.X)
                .ThenBy(pos => pos.Y)
                .First();

            var queue = new Queue<Vector2i>();
            var group = new CellGroup();

            queue.Enqueue(start);
            unvisited.Remove(start);

            while (queue.TryDequeue(out var current))
            {
                group.CellsByPosition.Add(current, cells[current]);

                foreach (var direction in Neighbours)
                {
                    var next = current + direction;

                    if (!cells.ContainsKey(next))
                        continue;

                    if (!unvisited.Remove(next))
                        continue;

                    queue.Enqueue(next);
                }
            }

            groups.Add(group);
        }

        return groups;
    }

    private void UpdateReactors(
        EntityUid gridUid,
        List<CellGroup> groups)
    {
        var previous = _reactorsByGrid.GetValueOrDefault(gridUid)
                    ?? new List<RBMKReactor>();

        var previousById = previous.ToDictionary(reactor => reactor.Id);

        var overlaps = new List<(int Count, int OldId, int NewIndex)>();

        for (var oldIndex = 0; oldIndex < previous.Count; oldIndex++)
        {
            var oldReactor = previous[oldIndex];

            for (var newIndex = 0; newIndex < groups.Count; newIndex++)
            {
                var count = oldReactor.Cells.Count(
                    groups[newIndex].CellEntities.Contains);

                if (count > 0)
                    overlaps.Add((count, oldReactor.Id, newIndex));
            }
        }

        var assignedIds = new Dictionary<int, int>();
        var usedOldIds = new HashSet<int>();

        foreach (var overlap in overlaps
                    .OrderByDescending(entry => entry.Count)
                    .ThenBy(entry => entry.OldId)
                    .ThenBy(entry => entry.NewIndex))
        {
            if (usedOldIds.Contains(overlap.OldId) ||
                assignedIds.ContainsKey(overlap.NewIndex))
                continue;

            usedOldIds.Add(overlap.OldId);
            assignedIds.Add(overlap.NewIndex, overlap.OldId);
        }

        foreach (var oldReactor in previous)
        {
            foreach (var cell in oldReactor.Cells)
            {
                if (_cellToReactor.TryGetValue(cell, out var current) &&
                    ReferenceEquals(current, oldReactor))
                {
                    _cellToReactor.Remove(cell);
                }
            }
        }

        var newReactors = new List<RBMKReactor>(groups.Count);

        for (var i = 0; i < groups.Count; i++)
        {
            RBMKReactor reactor;

            if (assignedIds.TryGetValue(i, out var oldId) &&
                previousById.TryGetValue(oldId, out var existing))
            {
                existing.ReplaceCells(gridUid, groups[i].CellsByPosition);
                reactor = existing;
            }
            else
            {
                reactor = new RBMKReactor(
                    _nextReactorId++,
                    gridUid,
                    groups[i].CellsByPosition);
            }

            newReactors.Add(reactor);

            foreach (var cell in reactor.Cells)
                _cellToReactor[cell] = reactor;
        }

        for (var i = 0; i < newReactors.Count; i++)
        {
            var sourceIds = overlaps
                .Where(entry => entry.NewIndex == i)
                .Select(entry => entry.OldId)
                .Distinct()
                .OrderBy(id => id)
                .ToArray();

            var reactor = newReactors[i];

            if (sourceIds.Length == 0)
            {
                Log.Info(
                    $"[RBMK] Reactor detected: ID={reactor.Id}, " +
                    $"Grid={gridUid}, Cells={reactor.Cells.Count}");
            }
            else if (sourceIds.Length > 1)
            {
                Log.Info(
                    $"[RBMK] Reactors merged: [{string.Join(", ", sourceIds)}] " +
                    $"-> ID={reactor.Id}, Grid={gridUid}, " +
                    $"Cells={reactor.Cells.Count}");
            }
        }

        foreach (var oldReactor in previous)
        {
            var targetIndices = overlaps
                .Where(entry => entry.OldId == oldReactor.Id)
                .Select(entry => entry.NewIndex)
                .Distinct()
                .OrderBy(index => index)
                .ToArray();

            if (targetIndices.Length == 0)
            {
                Log.Info(
                    $"[RBMK] Reactor removed: ID={oldReactor.Id}, Grid={gridUid}");
            }
            else if (targetIndices.Length > 1)
            {
                var targetIds = targetIndices
                    .Select(index => newReactors[index].Id)
                    .ToArray();

                Log.Info(
                    $"[RBMK] Reactor split: ID={oldReactor.Id} " +
                    $"-> [{string.Join(", ", targetIds)}], Grid={gridUid}");
            }
        }

        if (newReactors.Count == 0)
            _reactorsByGrid.Remove(gridUid);
        else
            _reactorsByGrid[gridUid] = newReactors;
    }


    private void RemoveGrid(EntityUid gridUid)
    {
        if (!_reactorsByGrid.Remove(gridUid, out var reactors))
            return;

        foreach (var reactor in reactors)
        {
            Log.Info($"[RBMK] Reactor removed: ID={reactor.Id}, Grid={gridUid} (grid removed)");
            foreach (var cell in reactor.Cells)
            {
                if (_cellToReactor.TryGetValue(cell, out var current) &&
                    ReferenceEquals(current, reactor))
                {
                    _cellToReactor.Remove(cell);
                }
            }
        }
    }

    public IReadOnlyList<RBMKReactor> GetReactors(EntityUid gridUid)
    {
        return _reactorsByGrid.TryGetValue(gridUid, out var reactors)
            ? reactors
            : Array.Empty<RBMKReactor>();
    }

    public bool TryGetReactor(
        EntityUid cell,
        out RBMKReactor? reactor)
    {
        return _cellToReactor.TryGetValue(cell, out reactor);
    }

    public IEnumerable<RBMKReactor> GetAllReactors()
    {
        return _reactorsByGrid.Values.SelectMany(reactors => reactors);
    }

    private sealed class CellGroup
    {
        public readonly Dictionary<Vector2i, EntityUid> CellsByPosition = new();

        public HashSet<EntityUid> CellEntities =>
            CellsByPosition.Values.ToHashSet();
    }
}
