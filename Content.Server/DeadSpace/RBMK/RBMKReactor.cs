namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKReactor
{
    private readonly HashSet<EntityUid> _cells = new();
    private readonly Dictionary<Vector2i, EntityUid> _cellsByPosition = new();

    public int Id { get; }

    public EntityUid GridUid { get; private set; }

    public IReadOnlyCollection<EntityUid> Cells => _cells;

    public IReadOnlyDictionary<Vector2i, EntityUid> CellsByPosition => _cellsByPosition;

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

        foreach (var (position, uid) in cells)
        {
            _cellsByPosition[position] = uid;
            _cells.Add(uid);
        }
    }
}
