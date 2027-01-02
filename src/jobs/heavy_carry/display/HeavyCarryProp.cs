using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The same model lies on the ground and rises between the carriers' hands.</summary>
internal sealed class HeavyCarryProp : Prop {
    private const float HandHeight = .82f, Flange = .039f;
    private const float HandsOnBeam = .45f;
    private readonly HeavyLoad load;
    private readonly Aabb hitBox;
    private float lift;
    private bool placed;
    private SteelSupportFitting? fitting;
    internal float Grasp => Kind == ThingKind.SteelBeam ? Mathf.SmoothStep(0, HandsOnBeam, lift) : 1;
    internal float Lift => Kind == ThingKind.SteelBeam ? Mathf.SmoothStep(HandsOnBeam, 1, lift) : lift;
    internal Vector2 Center { get; private set; }
    internal float Angle { get; private set; }
    internal LogSplitMotion? Splitting;

    internal HeavyCarryProp(ThingKind kind) {
        Kind = kind;
        load = HeavyLoad.Of(kind)!.Value;
        var size = new Vector3(load.Length, load.Height, load.Width);
        hitBox = new Aabb(size * -.5f, size).Grow(.08f);
        if (kind == ThingKind.Log) {
            var bark = Wood("6d4b33");
            var cut = Wood("c59360");
            var heartwood = Wood("a8784a");
            var turn = new Vector3(0, 0, 90);
            Cylinder(Body, load.Width / 2, load.Width * .46f, load.Length, Vector3.Zero, bark, turn, 9);
            foreach (int end in new[] { -1, 1 }) {
                float radius = load.Width * (end > 0 ? .46f : .5f);
                var edge = Vector3.Right * (end * load.HalfLength);
                Cylinder(Body, radius * .90f, radius * .90f, .006f, edge, cut, turn, 9);
                Cylinder(Body, radius * .59f, radius * .59f, .006f, edge + new Vector3(end * .004f, .012f, .008f), heartwood, turn, 9);
            }
        } else BuildBeam(Body, load, BeamSteel);
        Body.Position = Vector3.Up * (load.Height * .5f);
    }

    internal static StandardMaterial3D BeamSteel => Metal("77808a", .55f, .65f);

    /// <summary>The same web and flanges form in the mold and rise between the carriers.</summary>
    internal static void BuildBeam(Node3D parent, HeavyLoad load, StandardMaterial3D steel) {
        const float web = .036f;
        Box(parent, new Vector3(load.Length, load.Height - 2 * Flange, web), Vector3.Zero, steel);
        for (int i = -1; i <= 1; i += 2)
            Box(parent, new Vector3(load.Length, Flange, load.Width), Vector3.Up * (i * (load.Height - Flange) * .5f), steel);
    }

    internal void Place(World world, Thing thing, bool live, float dt) {
        bool wasFitting = fitting != null;
        fitting = live && Kind == ThingKind.SteelBeam ? world.Mines.Steel.Fitting(thing) : null;
        if (fitting is { } fit) {
            Center = fit.Center;
            Angle = fit.Axis.Angle();
            float heightAboveFloor = Mathf.Lerp(HandHeight + load.Height * .22f, MinePassage.Ceiling - load.Height / 2, fit.Raise);
            Root.Position = WorldView.To3(Center, world.WalkingHeight(Center) + heightAboveFloor);
            Root.Rotation = Vector3.Down * Angle;
            Body.Position = Vector3.Zero;
            return;
        }
        if (wasFitting) placed = false;
        float wanted = thing.HeavyCarried && live ? 1 : 0;
        bool smooth = world.Remote && placed && live && (wanted > 0 || lift > 0);
        bool beam = Kind == ThingKind.SteelBeam;
        lift = placed && live ? Mathf.MoveToward(lift, wanted, dt * (beam ? 1.7f : 2.6f)) : wanted;
        var center = smooth ? Net.Glide(Center, thing.Pos, dt) : thing.Pos;
        float angle = smooth ? Mathf.LerpAngle(Angle, thing.Rotation, 1 - MathF.Exp(-dt * Net.GlideRate)) : thing.Rotation;
        // A carrier can already be steering. Let the bottom flange clear the tray before taking that first step.
        if (beam && placed && live && (wanted > 0 || lift > 0) && Center.DistanceSquaredTo(thing.Pos) < 4) {
            float step = dt * (wanted > 0 ? Mathf.SmoothStep(.12f, .65f, Lift) : 1);
            center = Center.MoveToward(center, 2.5f * step);
            angle = Mathf.RotateToward(Angle, angle, 2 * step);
        }
        Center = center;
        Angle = angle;
        var way = Vector2.FromAngle(Angle);
        var left = load.End(Center, Angle, false);
        var right = load.End(Center, Angle, true);
        placed = true;
        float blend = beam ? Lift : Mathf.SmoothStep(0, 1, lift);
        float low = world.WalkingHeight(Center);
        float a = world.WalkingHeight(left), b = world.WalkingHeight(right);
        float height = Mathf.Lerp(low + load.Height * .5f, (a + b) * .5f + HandHeight + load.Height * .22f, blend);
        // Raising the ends by different amounts keeps the same grip height above both sets of feet on a slope.
        var axis = new Vector3(way.X, blend * (b - a) / (2 * load.CarrierDistance), way.Y).Normalized();
        var across = new Vector3(-way.Y, 0, way.X);
        Root.Position = WorldView.To3(Center, height);
        Root.Basis = new Basis(axis, across.Cross(axis).Normalized(), across);
        Body.Position = Vector3.Zero;
    }

    internal bool Pick(Vector3 origin, Vector3 ray, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * ray, hitBox, out distance);
    }

    internal void Hold(World world, ActorRig rig, ActorState state, bool far, bool releasing, float dt) {
        var ahead = Vector2.FromAngle(Angle);
        var foot = load.End(Center, Angle, far);
        float yaw = ActorAnimation.Yaw(far ? -ahead : ahead, state.Yaw);
        int side = 0;
        if (fitting is { } fit) {
            side = (state.Position - fit.Center).Dot(fit.Axis) > 0 ? 1 : -1;
            foot = fit.Stand(side);
            var target = fit.Grip(side).Lerp(fit.Post(side), fit.Brace);
            yaw = ActorAnimation.Yaw(target - foot, state.Yaw);
            state.Yaw = yaw;
            state.Turning.Hold(yaw);
        }
        float grasp = fitting != null ? 1 : Grasp;
        var stand = new Transform3D(new Basis(Vector3.Up, yaw), WorldView.To3(foot, world.WalkingHeight(foot)));
        rig.Root.Transform = grasp == 1 ? stand : rig.Root.Transform.InterpolateWith(stand, grasp);
        float plant = grasp;
        if (state.CarriedBeam != 0) {
            if (releasing && grasp < 1) {
                // A worker may already be heading back to the post. Step out of the crouch at walking speed.
                var target = rig.Root.Position;
                if (state.BeamStep.DistanceSquaredTo(target) < 4)
                    rig.Root.Position = state.BeamStep.MoveToward(target, dt * 3.4f);
                float behind = target.DistanceTo(rig.Root.Position);
                plant = Mathf.Max(grasp, Mathf.SmoothStep(0, .34f, behind));
                if (plant == 0) { state.CarriedBeam = 0; state.HeavyCarryFeet?.Reset(); return; }
                foot = new Vector2(rig.Root.Position.X, rig.Root.Position.Z);
                yaw = rig.Root.Rotation.Y;
            }
            state.BeamStep = rig.Root.Position;
        }
        var gait = state.HeavyCarryFeet ??= new AimGait();
        gait.Advance(foot, yaw, dt);
        if (fitting is { } work) {
            state.CarriedBeam = 0;
            SteelSupportFrame.Fit(rig, state, work, side, Root.Position.Y, gait.Dip);
        } else if (state.CarriedBeam != 0) {
            if (grasp > 0) HoldBeam(rig, far, gait.Dip);
        } else {
            var pose = state.Pose;
            float bend = 1 - Lift;
            pose = pose with { Lean = 11 + 29 * bend, Hips = pose.HipHeight - .24f * bend - gait.Dip };
            rig.HoldHeavyLoad(pose, Grip(far, true), Grip(far, false), Lift);
        }
        foreach (bool left in (ReadOnlySpan<bool>)[true, false]) {
            var (at, lift, _) = gait.Boot(left);
            var ankle = WorldView.To3(at, world.WalkingHeight(at) + ActorAnimation.AboveSole + lift);
            var boot = new Transform3D(Basis.Identity, rig.Root.ToLocal(ankle));
            if (plant < 1) boot = rig.BootTransform(left).InterpolateWith(boot, plant);
            rig.PlaceBoot(left, boot.Origin, boot.Basis);
        }
    }

    private void HoldBeam(ActorRig rig, bool far, float dip) {
        var pose = new Pose(Lean: Mathf.Lerp(47, 11, Lift), Head: 8, Hips: Mathf.Lerp(.42f, .79f - dip, Lift));
        var into = rig.Root.GlobalTransform.AffineInverse();
        rig.WorkAtGrips(Pose.Lerp(rig.ShownPose, pose, Grasp), Grasp, into * Grip(far, true), into * Grip(far, false),
            Mathf.SmoothStep(.12f, 1, Grasp));
    }

    internal Vector3 Grip(bool far, bool left) {
        float side = far ? 1 : -1;
        // The upper flange leaves room for the palms even while the lower one still rests on the tray.
        float height = Kind == ThingKind.Log ? load.Height * -.28f : load.Height * .5f - Flange;
        return Body.ToGlobal(new Vector3(side * (load.HalfLength - .035f), height, side * (left ? 1 : -1) * load.Width * .36f));
    }
}
