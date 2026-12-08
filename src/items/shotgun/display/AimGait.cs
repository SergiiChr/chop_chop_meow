using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The feet of someone who faces one way and steps another, as a player aiming a shotgun does: each boot stays on the
/// ground where it landed while the body passes over it, then swings to where the body is going.
/// Standing, a boot left behind by a turn or a stop steps back under the hips.
/// </summary>
internal sealed class AimGait {
    /// <summary>Seconds two steps take at a run, and the share of them a boot is down.</summary>
    private const float Cycle = .64f, Down = .3f;
    /// <summary>Metres a boot lifts in a running step and in a step taken standing, and seconds a standing step takes.</summary>
    private const float RunLift = .14f, ShuffleLift = .05f, ShuffleSeconds = .17f;
    /// <summary>Metres a standing boot may be from its place under the hips before it steps back there.</summary>
    private const float Slack = .13f;
    /// <summary>Metres a second below which the body counts as standing.</summary>
    private const float Moving = .5f;
    /// <summary>How far to each side of the middle a boot stands, wider than a walk's for a steady stance.</summary>
    private const float Stand = .13f;
    /// <summary>How far ahead of the hips the left boot stands and the right one behind, as a shooter's feet do.</summary>
    private const float Stagger = .07f;

    private struct Foot {
        /// <summary>Where the boot is on the ground, and where its step began and is going.</summary>
        public Vector2 At, From, To;
        /// <summary>How far through its step the boot is, or below zero while it is down.</summary>
        public float Step;
        public float Seconds, Lift;
        public readonly bool Down => Step < 0;
    }

    private Foot left, right;
    private float clock, speed;
    private Vector2 last, way;
    private bool started, running;

    /// <summary>How far the hips sink below standing for this stance, deeper the faster the feet go.</summary>
    public float Dip { get; private set; }
    /// <summary>Whether a boot came down on this frame, for its sound.</summary>
    public bool Landed { get; private set; }
    /// <summary>The way the body moves over the ground, a unit vector, and how fast against a jog.</summary>
    public Vector2 Way => way;
    public float Pace => Math.Clamp(speed / 4.2f, 0, 1.4f);

    /// <summary>Forgets the feet, so the next frame stands them under the hips.</summary>
    public void Reset() => started = false;
    public bool Started => started;

    /// <summary>Stands the boots where a rig has them now, so the first step starts from the pose just shown.</summary>
    public void Start(Vector2 position, Vector2 leftBoot, Vector2 rightBoot) {
        left = new Foot { At = leftBoot, Step = -1 };
        right = new Foot { At = rightBoot, Step = -1 };
        last = position; speed = 0; running = false; started = true;
    }

    /// <summary>Moves the feet on for a frame under a body at <paramref name="position"/> facing <paramref name="yaw"/>.</summary>
    public void Advance(Vector2 position, float yaw, float dt) {
        Landed = false;
        if (!started || position.DistanceSquaredTo(last) > 9) Start(position, Home(position, yaw, true), Home(position, yaw, false));
        if (dt <= 0) return;
        var velocity = (position - last) / dt;
        last = position;
        speed = Mathf.Lerp(speed, velocity.Length(), 1 - MathF.Exp(-14 * dt));
        bool moves = velocity.Length() > Moving;
        if (moves) way = velocity.Normalized();
        if (moves && !running) {
            // The boot further back along the way lifts first.
            bool leftBehind = (left.At - right.At).Dot(way) < 0;
            clock = leftBehind ? Down : Down + .5f;
        }
        running = moves;
        if (running) {
            float before = clock;
            clock = (clock + dt / Cycle) % 1;
            Run(ref left, Phase(before), Phase(clock), position, yaw, true, velocity);
            Run(ref right, Phase(before + .5f), Phase(clock + .5f), position, yaw, false, velocity);
        } else {
            Settle(ref left, ref right, position, yaw, true, dt);
            Settle(ref right, ref left, position, yaw, false, dt);
        }
        Dip = Mathf.Lerp(Dip, .03f + .045f * Pace, 1 - MathF.Exp(-10 * dt));
    }

    private static float Phase(float clock) => clock % 1;

    /// <summary>Where a boot stands under hips at a place, facing a way: to its own side, the left a little ahead.</summary>
    private static Vector2 Home(Vector2 position, float yaw, bool left) {
        var forward = ActorAnimation.Forward(yaw);
        return position + BodySide.Out(forward, left ? BodySide.Left : BodySide.Right) * Stand + forward * (left ? Stagger : -Stagger);
    }

    /// <summary>A boot at a run: down for the first part of its turn of the cycle, then in the air to where the body will be.</summary>
    private void Run(ref Foot foot, float before, float now, Vector2 position, float yaw, bool isLeft, Vector2 velocity) {
        if (now < Down) {
            if (foot.Down) return;
            // Its turn on the ground has come: it lands where its step was going, or where it is when it began another way.
            if (now < before) foot.At = foot.To;
            foot.Step = -1; Landed = true;
            return;
        }
        if (foot.Down) { foot.From = foot.At; foot.Seconds = (1 - Down) * Cycle; foot.Lift = RunLift * Math.Clamp(Pace, .35f, 1); }
        float share = (now - Down) / (1 - Down), left = (1 - share) * foot.Seconds;
        // It comes down ahead of where the hips will be, by half of what they cover while it is down.
        foot.To = Home(position + velocity * left, yaw, isLeft) + velocity * (Down * Cycle / 2);
        foot.Step = share;
        foot.At = foot.From.Lerp(foot.To, Mathf.SmoothStep(0, 1, share));
    }

    /// <summary>A boot of a standing body: it finishes a step under way, and steps back under the hips when left too far from them, one boot at a time.</summary>
    private void Settle(ref Foot foot, ref Foot other, Vector2 position, float yaw, bool isLeft, float dt) {
        var home = Home(position, yaw, isLeft);
        if (foot.Down) {
            if (!other.Down || foot.At.DistanceTo(home) <= Slack) return;
            foot.From = foot.At; foot.Step = 0; foot.Seconds = ShuffleSeconds; foot.Lift = ShuffleLift;
        }
        foot.To = home;
        foot.Step += dt / Math.Min(foot.Seconds, ShuffleSeconds * 1.5f);
        if (foot.Step >= 1) { foot.At = foot.To; foot.Step = -1; Landed = true; return; }
        foot.At = foot.From.Lerp(foot.To, Mathf.SmoothStep(0, 1, foot.Step));
    }

    /// <summary>Where a boot is on the ground, how high it is lifted and how far through its step, or below zero while down.</summary>
    public (Vector2 At, float Lift, float Step) Boot(bool isLeft) {
        ref var foot = ref isLeft ? ref left : ref right;
        float lift = foot.Down ? 0 : foot.Lift * MathF.Sin(foot.Step * MathF.PI);
        return (foot.At, lift, foot.Step);
    }
}
