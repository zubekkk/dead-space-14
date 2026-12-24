
using Content.Shared.DeadSpace.RBMK;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKControlRodSystem : EntitySystem
{
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<
            RBMKControlRodComponent,
            TransformComponent>();

        while (query.MoveNext(out var uid, out var rod, out var xform))
        {
            if (!TryComp<RBMKCellComponent>(
                    xform.ParentUid,
                    out var channel))
                continue;

            if (channel.CellType != RBMKCellType.ControlRodChannel)
                continue;

            rod.Insertion = Math.Clamp(rod.Insertion, 0f, 100f);
            rod.TargetInsertion = Math.Clamp(
                rod.TargetInsertion,
                0f,
                100f);

            var difference = rod.TargetInsertion - rod.Insertion;

            if (Math.Abs(difference) < 0.001f)
                continue;

            var step = Math.Max(0f, rod.MovementSpeed) * frameTime;

            if (Math.Abs(difference) <= step)
            {
                rod.Insertion = rod.TargetInsertion;
            }
            else
            {
                rod.Insertion += Math.Sign(difference) * step;
            }
        }
    }

    public bool SetTargetInsertion(EntityUid uid, float target)
    {
        if (!TryComp<RBMKControlRodComponent>(uid, out var rod))
            return false;

        rod.TargetInsertion = Math.Clamp(target, 0f, 100f);
        return true;
    }
}
