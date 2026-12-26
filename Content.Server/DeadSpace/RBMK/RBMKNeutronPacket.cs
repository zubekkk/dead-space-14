using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public readonly struct RBMKNeutronPacket
{
    public EntityUid GridUid { get; }

    public Vector2i Destination { get; }

    public RBMKNeutronDirection Direction { get; }

    public RBMKNeutronGroup Group { get; }

    public double Amount { get; }

    public double ArrivalTime { get; }

    public double TravelTime { get; }

    public RBMKNeutronPacket(
        EntityUid gridUid,
        Vector2i destination,
        RBMKNeutronDirection direction,
        RBMKNeutronGroup group,
        double amount,
        double arrivalTime,
        double travelTime)
    {
        GridUid = gridUid;
        Destination = destination;
        Direction = direction;
        Group = group;
        Amount = amount;
        ArrivalTime = arrivalTime;
        TravelTime = travelTime;
    }
}

