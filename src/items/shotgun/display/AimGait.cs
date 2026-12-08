using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The feet of someone who faces one way and steps another, as a player aiming a shotgun does: each boot stays on the
/// ground where it landed while the body passes over it, then swings to where the body is going.
/// Standing, a boot left behind by a turn or a stop steps back under the hips.
/// </summary>
internal sealed class AimGait {
    /// <summary>
    /// Seconds two steps take on the move, quicker and shorter than a jog's, and the share of them a boot is down.
    /// A boot lands <see cref="LandsAhead"/> of what the hips cover while it is down ahead of them, and leaves the
    /// ground the rest of that behind them.
    /// </summary>
    private const float Cycle = .46f, Down = .26f, LandsAhead = .34f;
    /// <summary>Metres a boot lifts in a step on the move and in a step taken standing, and seconds a standing step takes.</summary>
    private const float RunLift = .13f, ShuffleLift = .05f, ShuffleSeconds = .17f;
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
        /// <summary>How high the boot was when the feet were taken over in the air, which it comes down from through its first step.</summary>
        public float Drop;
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

    /// <summary>Metres off the ground above which a boot taken over counts as in the air.</summary>
    private const float Airborne = .04f;

    /// <summary>
    /// Takes the boots over where a rig has them now, each given as its place on the ground and its height over it,
    /// so the first step starts from the pose just shown: a boot in the air carries on down from there.
    /// </summary>
    public void Start(Vector2 position, Vector3 leftBoot, Vector3 rightBoot) {
        left = Taken(leftBoot); right = Taken(rightBoot);
        last = position; speed = 0; running = false; started = true;
    }

    private static Foot Taken(Vector3 boot) {
        var at = new Vector2(boot.X, boot.Z);
        return boot.Y <= Airborne ? new Foot { At = at, Step = -1 }
            : new Foot { At = at, From = at, To = at, Step = 0, Seconds = ShuffleSeconds, Lift = ShuffleLift, Drop = boot.Y };
    }

    /// <summary>Moves the feet on for a frame under a body at <paramref name="position"/> facing <paramref name="yaw"/>.</summary>
    public void Advance(Vector2 position, float yaw, float dt) {
        Landed = false;
        if (!started || position.DistanceSquaredTo(last) > 9) Start(position, OnGround(Home(position, yaw, true)), OnGround(Home(position, yaw, false)));
        if (dt <= 0) return;
        var velocity = (position - last) / dt;
        last = position;
        speed = Mathf.Lerp(speed, velocity.Length(), 1 - MathF.Exp(-14 * dt));
        bool moves = velocity.Length() > Moving;
        if (moves) way = velocity.Normalized();
        if (moves && !running) {
            // A boot already in the air is halfway through its step; otherwise the boot further back along the way lifts first.
            const float midStep = Down + (1 - Down) / 2;
            bool leftBehind = (left.At - right.At).Dot(way) < 0;
            clock = !left.Down ? midStep : !right.Down ? midStep + .5f : leftBehind ? Down : Down + .5f;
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
        Dip = Mathf.Lerp(Dip, .02f + .03f * Pace, 1 - MathF.Exp(-10 * dt));
    }

    private static float Phase(float clock) => clock % 1;

    private static Vector3 OnGround(Vector2 at) => new(at.X, 0, at.Y);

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
            foot.Step = -1; foot.Drop = 0; Landed = true;
            return;
        }
        if (foot.Down) { foot.From = foot.At; foot.Seconds = (1 - Down) * Cycle; foot.Lift = RunLift * Math.Clamp(Pace, .35f, 1); }
        float share = (now - Down) / (1 - Down), left = (1 - share) * foot.Seconds;
        // It comes down a little ahead of where the hips will be, so they pass over it while it is down.
        foot.To = Home(position + velocity * left, yaw, isLeft) + velocity * (Down * Cycle * LandsAhead);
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
        if (foot.Step >= 1) { foot.At = foot.To; foot.Step = -1; foot.Drop = 0; Landed = true; return; }
        foot.At = foot.From.Lerp(foot.To, Mathf.SmoothStep(0, 1, foot.Step));
    }

    /// <summary>Where a boot is on the ground, how high it is lifted and how far through its step, or below zero while down.</summary>
    public (Vector2 At, float Lift, float Step) Boot(bool isLeft) {
        ref var foot = ref isLeft ? ref left : ref right;
        // It lifts quickly off the ground and comes down more gently.
        float lift = foot.Down ? 0 : foot.Lift * MathF.Sin(MathF.Pow(foot.Step, .7f) * MathF.PI) + foot.Drop * (1 - Mathf.SmoothStep(0, 1, foot.Step));
        return (foot.At, lift, foot.Step);
    }
}
