using ChopChopMeow;
using Godot;
using static Checks;

internal static class SurfaceCrossingSteps {
    internal static readonly (float Height, SurfaceCrossingTier Tier)[] AscentHeights = [
        (.17f, SurfaceCrossingTier.StepUp), (.40f, SurfaceCrossingTier.PushStep), (.67f, SurfaceCrossingTier.HandStep),
        (1.08f, SurfaceCrossingTier.LegOver), (1.56f, SurfaceCrossingTier.MuscleUp)
    ];
    internal static readonly (float Height, SurfaceCrossingTier Tier)[] DescentHeights = [
        (.29f, SurfaceCrossingTier.StepDown), (.67f, SurfaceCrossingTier.HopDown), (1.01f, SurfaceCrossingTier.JumpDown),
        (1.60f, SurfaceCrossingTier.HandLanding)
    ];

    internal sealed class FlatSurface(Vector2 edge) : IWalkingSurface {
        internal Vector2 Edge => edge;
        internal float Height { get; set; }
        internal float Slope { get; set; }

        internal Thing? Owner { get; set; }

        public Thing? OwnerAt(Vector2 at) => HeightAt(at, out _) != null ? Owner : null;

        public float? HeightAt(Vector2 at, out bool nearby) {
            var offset = at - edge;
            nearby = offset.X >= -2.2f && offset.X <= 6.2f && Mathf.Abs(offset.Y) <= 7.2f;
            return offset.X >= 0 && offset.X <= 4 && Mathf.Abs(offset.Y) <= 5 ? Height + offset.X * Slope : null;
        }
    }

    /// <summary>A high face with lower approaches off to one side.</summary>
    internal sealed class RampPlatform(Vector2 edge) : IWalkingSurface {
        internal float Top { get; init; } = 2.10f;

        public float? HeightAt(Vector2 at, out bool nearby) {
            var offset = at - edge;
            nearby = offset.X >= -2.2f && offset.X <= 6.2f && offset.Y >= -6.2f && offset.Y <= 10.2f;
            if (offset.X < 0 || offset.X > 4 || offset.Y < -4 || offset.Y > 8) return null;
            return Top * (1 - Mathf.Clamp((offset.Y - 4) / 4, 0, 1));
        }
    }

    /// <summary>
    /// Walks a worker from just before a ramp platform's face to just past it and gives how far they went along the face
    /// to find a way up, failing if they never arrive.
    /// </summary>
    internal static float WorkerDetourOntoRamp(World world, Vector2 edge, Worker worker) {
        var destination = edge + Vector2.Right * 1.35f;
        float detour = 0;
        for (int frame = 0; frame < 900; frame++) {
            detour = Mathf.Max(detour, worker.Pos.Y - edge.Y);
            if (world.Walk(worker, destination, 1 / 60f, reach: .13f, exact: true)) break;
        }
        Require(worker.Pos.DistanceTo(destination) < .13f,
            $"the worker must reach the platform, detoured {detour:F2} m and ended at {worker.Pos - edge}");
        return detour;
    }

    /// <summary>Holds a walk at a ledge for two seconds and gives how far past the edge the player ended.</summary>
    internal static float PushIntoLedge(World world, FlatSurface surface, bool towardSurface) {
        var direction = towardSurface ? Vector2.Right : Vector2.Left;
        world.Player = surface.Edge - direction * 1.45f;
        for (int frame = 0; frame < 120; frame++) world.MovePlayer(direction * (world.PlayerSpeed / 60), 1 / 60f);
        return (world.Player - surface.Edge).Dot(direction);
    }

    internal static FlatSurface InstallSurface(World world) {
        var edge = Terrain.Spawn + new Vector2(5, 3);
        Require(World.Open(edge) && Terrain.LevelGroundAround(edge), "the fixture needs level, dry valley ground");
        var surface = new FlatSurface(edge);
        world.WalkingSurfaces.Add(surface);
        return surface;
    }

    /// <summary>Walks off a high ledge and reads contact and knee travel from the posed rig.</summary>
    internal static (int BracedFrames, float Runout, float KneeSideStep) HandLandOffPlatform(
        World world, FlatSurface surface, bool movingOn = false) {
        const float dt = 1 / 60f;
        var direction = Vector2.Left;
        world.Player = surface.Edge - direction * 1.45f;
        var feet = new SurfaceStep();
        float yaw = ActorAnimation.Yaw(direction, 0), time = 0;
        bool landing = false;
        Vector3? planted = null;
        int frames = 0, longest = 0;
        float kneeSideStep = 0;
        Vector2? previousKnees = null;
        var rig = new ActorRig(ActorSkin.Player);
        try {
            for (int frame = 0; frame < 180; frame++) {
                var was = world.Player;
                world.MovePlayer(landing && !movingOn ? Vector2.Zero : direction * world.PlayerSpeed * dt, dt);
                time += ActorAnimation.Advance(ActorAction.Jog, dt, world.Player.DistanceTo(was));
                var motion = world.Me.SurfaceCrossing;
                var gait = ActorAnimation.PoseAt(ActorAction.Jog, time, true);
                var pose = feet.Stand(world, gait, world.Player, yaw, dt, motion: motion);
                if (motion.Crossing is not SurfaceCrossing crossing) {
                    if (landing) break;
                    continue;
                }
                Require(crossing.Tier == SurfaceCrossingTier.HandLanding, "the tall drop must use a hand landing");
                if (landing) Require(motion.MovingOn == movingOn, "the committed landing must follow the held movement");
                landing = true;
                var at = world.Player + feet.Offset;
                var root = new Transform3D(new Basis(Vector3.Up, feet.Yaw), WorldView.To3(at, feet.Height));
                rig.Root.Transform = root;
                rig.Show(feet.Brace(pose, root, leftFree: true, rightFree: true), null, false);
                feet.PlaceBoots(rig);
                if (motion.Phase is > .50f and < .84f) {
                    var knees = new Vector2(KneeToSide(rig, true), KneeToSide(rig, false));
                    if (previousKnees is Vector2 lastKnees) {
                        var change = (knees - lastKnees).Abs();
                        kneeSideStep = Mathf.Max(kneeSideStep, Mathf.Max(change.X, change.Y));
                    }
                    previousKnees = knees;
                }
                var contact = LoadedPalm(rig, root, surface.Edge);
                if (contact == null) { planted = null; frames = 0; } else if (planted is not Vector3 previous || previous.DistanceTo(contact.Value) > .035f) {
                    planted = contact; frames = 1;
                } else longest = Mathf.Max(longest, ++frames);
            }
        } finally { rig.Root.Free(); }
        Require(landing && world.Me.SurfaceCrossing.Crossing == null, "the walker must finish the hand landing after letting go");
        return (longest, (world.Player - surface.Edge).Dot(direction), kneeSideStep);
    }

    private static float KneeToSide(ActorRig rig, bool left) {
        var (hip, knee, _) = rig.LegJoints(left);
        return knee.X - hip.X;
    }

    private static Vector3? LoadedPalm(ActorRig rig, Transform3D root, Vector2 edge) {
        var (leftHip, leftKnee, leftAnkle) = rig.LegJoints(true);
        var (rightHip, rightKnee, rightAnkle) = rig.LegJoints(false);
        // This fixture heads west toward level ground. The leading sole is in front of the lowered trailing knee.
        bool leftLeads = (root * leftAnkle).X < (root * rightAnkle).X;
        var knee = root * (leftLeads ? rightKnee : leftKnee);
        var hip = root * (leftLeads ? rightHip : leftHip);
        var (toe, heel) = rig.BootSole(leftLeads);
        toe = root * toe; heel = root * heel;
        float foot = (toe.X + heel.X) / 2;
        if (knee.Y is < -.025f or > .24f || knee.X - foot < .12f || Mathf.Abs(toe.Y) > .045f ||
            Mathf.Abs(heel.Y) > .045f || hip.Y >= .47f || foot >= edge.X) return null;
        var palm = root * rig.HandPad(!leftLeads);
        var elbow = root * rig.Elbow(!leftLeads);
        return palm.X < edge.X && Mathf.Abs(palm.Y) < .045f && elbow.Y > palm.Y + .06f ? palm : null;
    }

    /// <summary>Walks over a raised or recessed edge at an angle, checking the shown support through the crossing.</summary>
    internal static void Cross(World world, FlatSurface surface, bool towardSurface, float change, SurfaceCrossingTier expected) {
        const float dt = 1 / 60f, approach = 1.7f, clear = 1.85f;
        var direction = Vector2.Right.Rotated(.31f) * (towardSurface ? 1 : -1);
        world.Player = surface.Edge - direction * approach;
        float from = towardSurface ? 0 : surface.Height;
        float to = towardSurface ? surface.Height : 0;
        Require(world.CanStand(world.Player) && Mathf.IsEqualApprox(world.WalkingHeight(world.Player), from),
            $"the starting surface of the {change:F2} m crossing must support the walker at {from:F2} m");
        var target = surface.Edge + direction * clear;
        Require(world.CanStand(target) && Mathf.IsEqualApprox(world.WalkingHeight(target), to),
            $"the destination surface of the {change:F2} m crossing must support the walker at {to:F2} m");

        var feet = new SurfaceStep();
        float yaw = ActorAnimation.Yaw(direction, 0), time = 0, previous = from, largest = 0;
        int middle = 0;
        SurfaceCrossingTier? shown = null;
        for (int frame = 0; frame < 360; frame++) {
            if ((world.Player - surface.Edge).Dot(direction) >= clear && world.Me.SurfaceCrossing.Crossing == null) break;
            var was = world.Player;
            if (frame > 0) world.MovePlayer(direction * world.PlayerSpeed * dt, dt);
            shown ??= world.Me.SurfaceCrossing.Crossing?.Tier;
            time += ActorAnimation.Advance(ActorAction.Jog, dt, world.Player.DistanceTo(was));
            feet.Stand(world, ActorAnimation.PoseAt(ActorAction.Jog, time, true), world.Player, yaw, dt,
                motion: world.Me.SurfaceCrossing);
            largest = Mathf.Max(largest, Mathf.Abs(feet.Height - previous));
            float phase = (feet.Height - from) / change;
            if (phase > .15f && phase < .85f) middle++;
            previous = feet.Height;
        }
        Require(shown == expected, $"the {change:F2} m crossing must use {expected}, not {shown?.ToString() ?? "ordinary gait"}");
        Require((world.Player - surface.Edge).Dot(direction) >= clear,
            $"the angled {change:F2} m crossing must move the walker onto the other surface");
        Require(Mathf.Abs(feet.Height - to) < .03f,
            $"the {change:F2} m crossing must end at {to:F2} m, not {feet.Height:F2} m");
        Require(middle >= 3 && largest < .14f,
            $"the {change:F2} m crossing must show the change of height without a pop: {middle} frames, largest jump {largest:F3} m");
    }
}
