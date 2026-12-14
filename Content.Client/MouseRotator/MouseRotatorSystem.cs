using Content.Shared.MouseRotator;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Map;
using Robust.Shared.Timing;
using Content.Shared.CombatMode; //DS14
using Content.Shared.Vehicle.Components; //DS14

namespace Content.Client.MouseRotator;

/// <inheritdoc/>
public sealed partial class MouseRotatorSystem : SharedMouseRotatorSystem
{
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted || !_input.MouseScreenPosition.IsValid)
            return;

        var player = _player.LocalEntity;

        //DS14-start
        if (player == null)
            return;

        var target = player.Value;
        MouseRotatorComponent rotator;

        if (TryComp<VehicleOperatorComponent>(player.Value, out var operatorComp) &&
            operatorComp.Vehicle is { } vehicleUid &&
            TryComp<VehicleComponent>(vehicleUid, out var vehicle) &&
            vehicle.RotateInCombatMode &&
            TryComp<CombatModeComponent>(player.Value, out var combatMode) &&
            combatMode.IsInCombatMode &&
            TryComp<MouseRotatorComponent>(vehicleUid, out var vehicleRotator))
        {
            target = vehicleUid;
            rotator = vehicleRotator;
        }
        else if (!TryComp<MouseRotatorComponent>(player.Value, out rotator!))
        {
            return;
        }

        var xform = Transform(target);
        //DS14-end

        var coords = _input.MouseScreenPosition;
        var mapPos = _eye.PixelToMap(coords);

        if (mapPos.MapId == MapId.Nullspace)
            return;

        var angle = (mapPos.Position - _transform.GetMapCoordinates(target, xform: xform).Position).ToWorldAngle(); //DS14

        var curRot = _transform.GetWorldRotation(xform);

        // 4-dir handling is separate --
        // only raise event if the cardinal direction has changed
        if (rotator.Simple4DirMode)
        {
            var eyeRot = _eye.CurrentEye.Rotation; // camera rotation
            var angleDir = (angle + eyeRot).GetCardinalDir(); // apply GetCardinalDir in the camera frame, not in the world frame
            if (angleDir == (curRot + eyeRot).GetCardinalDir())
                return;

            var rotation = angleDir.ToAngle() - eyeRot; // convert back to world frame
            if (rotation >= Math.PI) // convert to [-PI, +PI)
                rotation -= 2 * Math.PI;
            else if (rotation < -Math.PI)
                rotation += 2 * Math.PI;
            RaisePredictiveEvent(new RequestMouseRotatorRotationEvent
            {
                Rotation = rotation,
                User = GetNetEntity(player.Value) //DS14
            });

            return;
        }

        // Don't raise event if mouse ~hasn't moved (or if too close to goal rotation already)
        var diff = Angle.ShortestDistance(angle, curRot);
        if (Math.Abs(diff.Theta) < rotator.AngleTolerance.Theta)
            return;

        if (rotator.GoalRotation != null)
        {
            var goalDiff = Angle.ShortestDistance(angle, rotator.GoalRotation.Value);
            if (Math.Abs(goalDiff.Theta) < rotator.AngleTolerance.Theta)
                return;
        }

        RaisePredictiveEvent(new RequestMouseRotatorRotationEvent
        {
            Rotation = angle,
            User = GetNetEntity(player.Value) //DS14
        });
    }
}
