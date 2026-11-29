using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Follows the walkable surface with the body and both boots, for steps of any shape or orientation.</summary>
internal struct SurfaceStep {
    internal bool Ready { get; private set; }
    internal float Height => height;
    internal float Yaw { get; private set; }
    internal Vector2 Offset => highStep.Offset;
    private HighStepPose highStep;
    internal readonly Pose CarryTool(Pose pose) => highStep.Active ? highStep.CarryTool(pose) : pose;
    internal readonly Pose Brace(Pose pose, Transform3D root, bool leftFree, bool rightFree) =>
        highStep.Active ? highStep.Brace(pose, root, leftFree, rightFree) : pose;
    internal readonly void PlaceBoots(ActorRig rig) => highStep.PlaceBoots(rig);
    private float height, speed;
    private Vector2 previous, travel;

    internal Pose Stand(World world, Pose pose, Vector2 at, float yaw, float dt, bool keepFacing = false) {
        Yaw = yaw;
        float floor = world.WalkingHeight(at, out bool nearSteps);
        var moved = at - previous;
        if (!nearSteps) {
            highStep = default; previous = at; height = floor; speed = 0; Ready = true;
            return pose;
        }
        var facing = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        bool relocated = !Ready || moved.LengthSquared() > 2.25f;
        if (relocated) {
            highStep = default; height = floor; speed = 0; travel = facing; Ready = true;
        } else if (moved.LengthSquared() > .000001f) travel = moved.Normalized();
        else if (travel == Vector2.Zero) travel = facing;
        previous = at;
        if ((highStep.Active || !relocated && moved.LengthSquared() > .000001f) &&
            highStep.Stand(world, pose, at, travel, floor, yaw, keepFacing, out var climb, out float support)) {
            height = support; speed = 0; Yaw = highStep.Yaw;
            return climb;
        }
        // Sample in the direction actually travelled, including backing or strafing in first person.
        const float reach = .67f;
        float ahead = world.WalkingHeight(at + travel * reach, floor);
        float behind = world.WalkingHeight(at - travel * reach, floor);
        float range = Math.Max(floor, Math.Max(ahead, behind)) - Math.Min(floor, Math.Min(ahead, behind));
        var across = facing.Orthogonal() * ActorAnimation.LegSide;
        if (range < .018f && Math.Abs(height - floor) < .004f &&
            Math.Abs(world.WalkingHeight(at + across, floor) - floor) < .018f &&
            Math.Abs(world.WalkingHeight(at - across, floor) - floor) < .018f) {
            height = floor; speed = 0;
            return pose;
        }
        float? ledge = null;
        if (Math.Abs(ahead - behind) > .32f) {
            // Several short treads can span a full stride. Carry the hips along the flight while each boot meets its tread.
            var (lo, hi) = HighStep.Halfway(world, at, travel, floor, behind, ahead, reach, 6);
            float phase = Mathf.SmoothStep(-.53f, .53f, -(lo + hi) / 2);
            ledge = Mathf.Lerp(behind, ahead, phase);
            float load = Mathf.Sin(phase * Mathf.Pi);
            pose = pose with {
                Hips = pose.HipHeight - .11f * load,
                Lean = pose.Lean + (ahead > behind ? 18 : 8) * load,
                Head = pose.Head + 7 * load,
                ElbowL = pose.ElbowL + 10 * load,
                ElbowR = pose.ElbowR + 10 * load
            };
        }
        return StairSteps.OnSurface(pose, world, at, facing, travel, floor, ahead - behind, ledge, ref height, ref speed, dt);
    }
}
