using System;
using Robust.Shared.Maths;

namespace Content.Shared.DeadSpace.RBMK;

public enum RBMKNeutronGroup : byte
{
    Fast,
    Thermal
}

public enum RBMKNeutronDirection : byte
{
    North,
    South,
    East,
    West
}

public static class RBMKNeutronDirectionExtensions
{
    public static Vector2i ToOffset(this RBMKNeutronDirection direction)
    {
        return direction switch
        {
            RBMKNeutronDirection.North => new Vector2i(0, 1),
            RBMKNeutronDirection.South => new Vector2i(0, -1),
            RBMKNeutronDirection.East => new Vector2i(1, 0),
            RBMKNeutronDirection.West => new Vector2i(-1, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };
    }
}
