using System.Linq;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKReactor
{
    private static readonly Vector2i[] Neighbours =
    {
        new(0, 1),
        new(0, -1),
        new(1, 0),
        new(-1, 0),
    };

    private readonly HashSet<EntityUid> _cells = new();
    private readonly Dictionary<Vector2i, EntityUid> _cellsByPosition = new();
    private readonly HashSet<Vector2i> _vacuumCells = new();

    public int Id { get; }

    public EntityUid GridUid { get; private set; }

    public IReadOnlyCollection<EntityUid> Cells => _cells;

    public IReadOnlyDictionary<Vector2i, EntityUid> CellsByPosition => _cellsByPosition;

    public IReadOnlySet<Vector2i> VacuumCells => _vacuumCells;

    public RBMKReactor(
        int id,
        EntityUid gridUid,
        IReadOnlyDictionary<Vector2i, EntityUid> cells)
    {
        Id = id;
        GridUid = gridUid;

        ReplaceCells(gridUid, cells);
    }

    internal void ReplaceCells(
        EntityUid gridUid,
        IReadOnlyDictionary<Vector2i, EntityUid> cells)
    {
        GridUid = gridUid;

        _cells.Clear();
        _cellsByPosition.Clear();
        _vacuumCells.Clear();

        foreach (var (position, uid) in cells)
        {
            _cellsByPosition[position] = uid;
            _cells.Add(uid);
        }

        RebuildVacuumCells();
    }

    private void RebuildVacuumCells()
    {
        if (_cellsByPosition.Count == 0)
            return;

        var minX = _cellsByPosition.Keys.Min(pos => pos.X);
        var maxX = _cellsByPosition.Keys.Max(pos => pos.X);
        var minY = _cellsByPosition.Keys.Min(pos => pos.Y);
        var maxY = _cellsByPosition.Keys.Max(pos => pos.Y);

        var outerMinX = minX - 1;
        var outerMaxX = maxX + 1;
        var outerMinY = minY - 1;
        var outerMaxY = maxY + 1;

        var exterior = new HashSet<Vector2i>();
        var queue = new Queue<Vector2i>();

        var start = new Vector2i(outerMinX, outerMinY);

        exterior.Add(start);
        queue.Enqueue(start);

        while (queue.TryDequeue(out var current))
        {
            foreach (var direction in Neighbours)
            {
                var next = current + direction;

                if (next.X < outerMinX || next.X > outerMaxX ||
                    next.Y < outerMinY || next.Y > outerMaxY)
                    continue;

                if (_cellsByPosition.ContainsKey(next))
                    continue;

                if (!exterior.Add(next))
                    continue;

                queue.Enqueue(next);
            }
        }

        for (var x = minX; x <= maxX; x++)
        {
            for (var y = minY; y <= maxY; y++)
            {
                var position = new Vector2i(x, y);

                if (_cellsByPosition.ContainsKey(position))
                    continue;

                if (exterior.Contains(position))
                    continue;

                _vacuumCells.Add(position);
            }
        }
    }
}
