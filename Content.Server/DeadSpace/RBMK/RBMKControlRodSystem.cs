using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKControlRodSystem : EntitySystem
{
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<RBMKControlRodCellComponent>();

        while (query.MoveNext(out var uid, out var channel))
        {
            channel.Insertion = Math.Clamp(
                channel.Insertion,
                0f,
                100f);

            channel.TargetInsertion = Math.Clamp(
                channel.TargetInsertion,
                0f,
                100f);

            var difference = channel.TargetInsertion - channel.Insertion;

            if (Math.Abs(difference) < 0.001f)
                continue;

            var step = Math.Max(0f, channel.MovementSpeed) * frameTime;

            if (Math.Abs(difference) <= step)
            {
                channel.Insertion = channel.TargetInsertion;
            }
            else
            {
                channel.Insertion += Math.Sign(difference) * step;
            }
        }
    }

    public bool SetTargetInsertion(EntityUid channelUid, float target)
    {
        if (!TryComp<RBMKControlRodCellComponent>(
                channelUid,
                out var channel))
            return false;

        channel.TargetInsertion = Math.Clamp(target, 0f, 100f);
        return true;
    }
}