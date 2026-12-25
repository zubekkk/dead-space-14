namespace Content.Server.DeadSpace.RBMK;

public readonly struct RBMKNeutronPacket
{
    public Vector2i Destination { get; }

    public RBMKNeutronDirection Direction { get; }

    public RBMKNeutronGroup Group { get; }

    public double Amount { get; }

    public double ArrivalTime { get; }

    public RBMKNeutronPacket(
        Vector2i destination,
        RBMKNeutronDirection direction,
        RBMKNeutronGroup group,
        double amount,
        double arrivalTime)
    {
        Destination = destination;
        Direction = direction;
        Group = group;
        Amount = amount;
        ArrivalTime = arrivalTime;
    }
}