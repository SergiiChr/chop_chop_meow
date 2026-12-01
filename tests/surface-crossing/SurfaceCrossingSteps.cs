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
        (1.60f, SurfaceCrossingTier.DropRoll)
    ];

    internal sealed class FlatSurface(Vector2 edge) : IWalkingSurface {
        internal Vector2 Edge => edge;
        internal float Height { get; set; }
        internal float LowerProbeReach { get; set; } = 2.2f;

        internal Thing? Owner { get; set; }

        public Thing? OwnerAt(Vector2 at) => HeightAt(at, out _) != null ? Owner : null;

        public float? HeightAt(Vector2 at, out bool nearby) {
            var offset = at - edge;
            nearby = offset.X >= -LowerProbeReach && offset.X <= 6.2f && Mathf.Abs(offset.Y) <= 7.2f;
            return offset.X >= 0 && offset.X <= 4 && Mathf.Abs(offset.Y) <= 5 ? Height : null;
        }
    }

    /// <summary>A high face with lower approaches off to one side.</summary>
    internal sealed class RampPlatform(Vector2 edge) : IWalkingSurface {
        public float? HeightAt(Vector2 at, out bool nearby) {
            var offset = at - edge;
            nearby = offset.X >= -2.2f && offset.X <= 6.2f && offset.Y >= -6.2f && offset.Y <= 10.2f;
            if (offset.X < 0 || offset.X > 4 || offset.Y < -4 || offset.Y > 8) return null;
            return 2.10f * (1 - Mathf.Clamp((offset.Y - 4) / 4, 0, 1));
        }
    }

    internal static FlatSurface InstallSurface(World world) {
        var edge = Terrain.Spawn + new Vector2(5, 3);
        Require(World.Open(edge) && Terrain.LevelGroundAround(edge), "the fixture needs level, dry valley ground");
        var surface = new FlatSurface(edge);
        world.WalkingSurfaces.Add(surface);
        return surface;
    }

    /// <summary>Walks off a high ledge and lets go of the movement input at the start of the roll.</summary>
    internal static (float Travel, float Runout, bool DrewPastProbe) RollOffPlatform(World world, FlatSurface surface) {
        const float dt = 1 / 60f;
        var direction = Vector2.Left;
        world.Player = surface.Edge - direction * 1.45f;
        var feet = new SurfaceStep();
        float yaw = ActorAnimation.Yaw(direction, 0), time = 0, travel = 0;
        float? firstTurn = null;
        bool rolling = false, reachedPastProbe = false, stayedDrawn = true;
        for (int frame = 0; frame < 180; frame++) {
            var was = world.Player;
            world.MovePlayer(rolling ? Vector2.Zero : direction * world.PlayerSpeed * dt, dt);
            time += ActorAnimation.Advance(ActorAction.Jog, dt, world.Player.DistanceTo(was));
            var motion = world.Me.SurfaceCrossing;
            feet.Stand(world, ActorAnimation.PoseAt(ActorAction.Jog, time, true), world.Player, yaw, dt, motion: motion);
            if (motion.Crossing == null) {
                if (rolling) break;
                continue;
            }
            Require(motion.Crossing.Value.Tier == SurfaceCrossingTier.DropRoll, "the drop must start a shoulder roll");
            rolling = true;
            if (motion.Phase is >= .60f and <= .92f) {
                float at = (world.Player + feet.Offset - surface.Edge).Dot(direction);
                firstTurn ??= at;
                travel = at - firstTurn.Value;
            }
            world.WalkingHeight(world.Player, out bool nearSteps);
            if (!nearSteps) { reachedPastProbe = true; stayedDrawn &= feet.Crossing; }
        }
        Require(rolling && world.Me.SurfaceCrossing.Crossing == null, "the walker must finish the roll after letting go");
        return (travel, (world.Player - surface.Edge).Dot(direction), reachedPastProbe && stayedDrawn);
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
