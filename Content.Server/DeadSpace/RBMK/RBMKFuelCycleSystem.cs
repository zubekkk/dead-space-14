
using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKFuelCycleSystem : EntitySystem
{
    private const double U239HalfLife = 23.45 * 60.0;
    private const double Np239HalfLife = 2.356 * 86400.0;

    private static readonly double U239DecayConstant =
        Math.Log(2.0) / U239HalfLife;

    private static readonly double Np239DecayConstant =
        Math.Log(2.0) / Np239HalfLife;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (frameTime <= 0f)
            return;

        var query = EntityQueryEnumerator<RBMKFuelRodComponent>();

        while (query.MoveNext(out var uid, out var fuel))
        {
            ProcessDecay(fuel, frameTime);
        }
    }

    private static void ProcessDecay(
        RBMKFuelRodComponent fuel,
        double deltaTime)
    {
        var initialU239 = Math.Max(0.0, fuel.U239);
        var initialNp239 = Math.Max(0.0, fuel.Np239);

        if (initialU239 <= 0.0 && initialNp239 <= 0.0)
            return;

        var u239Remaining =
            initialU239 * Math.Exp(-U239DecayConstant * deltaTime);

        var np239Remaining =
            initialNp239 * Math.Exp(-Np239DecayConstant * deltaTime)
            + initialU239 * U239DecayConstant
            / (Np239DecayConstant - U239DecayConstant)
            * (
                Math.Exp(-U239DecayConstant * deltaTime)
                - Math.Exp(-Np239DecayConstant * deltaTime)
            );

        var convertedToPu239 =
            initialU239 + initialNp239
            - u239Remaining - np239Remaining;

        fuel.U239 = u239Remaining;
        fuel.Np239 = Math.Max(0.0, np239Remaining);
        fuel.Pu239 += Math.Max(0.0, convertedToPu239);
    }
}
