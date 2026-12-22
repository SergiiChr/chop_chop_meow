using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// How wolves at a player in <paramref name="world"/> keep their distance: each closes in only to where its jaws reach,
/// and one whose body runs into another's steps aside.
/// </summary>
public sealed class WolfBodies(World world) {
    /// <summary>How far a wolf's body reaches ahead of where it stands to its nose and back to its tail's root, and half its width, in metres.</summary>
    public const float WolfNose = .76f, WolfTail = .5f, WolfHalfWidth = .18f;
    /// <summary>Metres a second a wolf steps back from a player who comes too close, and steps aside from another wolf in its way.</summary>
    public const float BackOffSpeed = 1.2f, SideStepSpeed = 3;
    /// <summary>How far from a player a wolf closing in on them stops, within biting reach of them.</summary>
    public const float StandOff = 1.05f;

    /// <summary>Where a wolf's body runs from the root of its tail to its nose, facing <paramref name="facing"/>.</summary>
    public static (Vector2 Tail, Vector2 Nose) Body(Wolf wolf, Vector2 facing) {
        return Along(wolf, facing == wolf.Pos ? Vector2.Right : (facing - wolf.Pos).Normalized());
    }

    /// <summary>
    /// How tall a wolf's body stands on the ground, how much higher a leap for the throat carries it, and how tall it
    /// stands reared up with a player's arm in its jaws, in metres.
    /// </summary>
    public const float StandingTop = .87f, LeapRise = .5f, RearedTop = 1.16f;

    /// <summary>How high off the ground the top of a wolf's body is: it rises through the first part of a leap for the throat, and stands taller reared up.</summary>
    public static float Top(Wolf wolf) {
        if (wolf.Leap <= 0 || !WolfSnap.InAir(wolf))
            return wolf.Side != 0 ? RearedTop : StandingTop + WolfCounter.Height(wolf);
        float flown = World.LeapSeconds - wolf.Leap;
        return StandingTop + LeapRise * Mathf.SmoothStep(.05f, .875f, flown / World.LeapSeconds) +
            Movement.Rise(flown, World.LeapSeconds);
    }

    /// <summary>
    /// A standing wolf as it is drawn, measured on its model in slices a tenth of a metre long from the tip of its tail to
    /// its nose: where each starts from its middle along the way it faces, half its width, and how far off the ground it
    /// begins and ends. Slices with the legs in them start at the ground.
    /// </summary>
    public static readonly (float From, float HalfWidth, float Low, float High)[] Drawn = [
        (-1, .03f, .62f, .69f), (-.9f, .06f, .6f, .71f), (-.8f, .07f, .58f, .73f), (-.7f, .07f, .58f, .74f), (-.6f, .1f, .54f, .73f),
        (-.5f, .15f, .09f, .76f), (-.4f, .16f, 0, .78f), (-.3f, .15f, 0, .82f), (-.2f, .15f, .45f, .82f), (-.1f, .15f, .47f, .84f),
        (0, .17f, .41f, .86f), (.1f, .18f, .37f, .88f), (.2f, .23f, 0, .87f), (.3f, .22f, 0, .97f), (.4f, .21f, .45f, 1.01f),
        (.5f, .17f, .58f, 1.06f), (.6f, .11f, .68f, .94f), (.7f, .06f, .78f, .9f), (.8f, .03f, .8f, .88f)
    ];
    /// <summary>How long each slice of <see cref="Drawn"/> is, in metres.</summary>
    public const float Slice = .1f;

    /// <summary>
    /// Where a wolf's shoulders begin, in metres ahead of its middle: from here forward, through its neck and head, it
    /// stands about as high as a sideways sweep's blade passes.
    /// </summary>
    public const float Shoulders = .3f;

    /// <summary>
    /// How far a point <paramref name="height"/> metres above the wolf's ground at <paramref name="at"/> is from the wolf as
    /// drawn, in metres; zero inside it. A leap or a rearing lifts the whole body by as much as it lifts its back.
    /// Only the part of the wolf from <paramref name="front"/> metres ahead of its middle forward counts.
    /// </summary>
    public static float GapTo(Wolf wolf, Vector2 at, float height, float front = float.NegativeInfinity) {
        var ahead = Vector2.FromAngle(wolf.Facing);
        var from = at - wolf.Pos;
        float along = from.Dot(ahead), across = Math.Abs(from.Cross(ahead)), lifted = height - (Top(wolf) - StandingTop), tall = Tall(wolf);
        float nearest = float.PositiveInfinity;
        foreach (var (start, half, low, high) in Drawn) {
            if (start < front) continue;
            float x = Math.Max(0, across - half), y = Math.Max(0, Math.Max(low * tall - lifted, lifted - high * tall));
            float z = Math.Max(0, Math.Max(start - along, along - start - Slice));
            nearest = Math.Min(nearest, x * x + y * y + z * z);
        }
        return MathF.Sqrt(nearest);
    }

    /// <summary>Where a wolf's body runs from the root of its tail to its nose, the way it faces (<see cref="Wolf.Facing"/>).</summary>
    public static (Vector2 Tail, Vector2 Nose) Body(Wolf wolf) => Along(wolf, Vector2.FromAngle(wolf.Facing));

    /// <summary>How tall a wolf stands as a share of its full height: a den's guard keeps low in its crawl.</summary>
    public static float Tall(Wolf wolf) => wolf.DenHunt is { WolfOut: true, Stage: not CaveDenStage.Standing } ? CaveDens.CrawlHeight : 1;

    private static (Vector2 Tail, Vector2 Nose) Along(Wolf wolf, Vector2 ahead) => (wolf.Pos - ahead * WolfTail, wolf.Pos + ahead * WolfNose);

    /// <summary>
    /// How far a wolf closing in on the acting player goes straight at them this tick, up to <paramref name="step"/>: on to
    /// <see cref="StandOff"/>, where its jaws reach them, or back to it at a walk when they come closer.
    /// </summary>
    public static float Closing(Wolf wolf, Vector2 at, float step, float dt) =>
        Math.Clamp(wolf.Pos.DistanceTo(at) - StandOff, -Math.Min(step, dt * BackOffSpeed), step);

    /// <summary>Steps a wolf aside by <paramref name="by"/>, which it does facing whichever way it faces (<see cref="Wolf.SteppedAside"/>).</summary>
    private void Shove(Wolf wolf, Vector2 by) {
        var from = wolf.Pos;
        wolf.Pos = world.Slide(from, by);
        wolf.SteppedAside += wolf.Pos - from;
    }

    /// <summary>
    /// Wolves at the acting player crowd round them without their bodies running into each other: one that overlaps another
    /// steps aside, unless it holds the player, by the jaws or in the air.
    /// </summary>
    public void KeepApart(List<Wolf> hunters, float dt, bool aroundFire) {
        // Over a player the pack has down, each wolf goes to a spot of its own by the body, clear of the others (WolfFeeding).
        if (world.S.Mauled) return;
        var at = world.DoorTug.Tugged ? world.DoorTug.TuggedTo : world.WolfSnap.BitePosition();
        for (int i = 0; i < hunters.Count; i++) for (int j = i + 1; j < hunters.Count; j++) {
            var a = hunters[i]; var b = hunters[j];
            bool holdsA = Holds(a) || world.HitStopLeft(a.Pos) >= dt, holdsB = Holds(b) || world.HitStopLeft(b.Pos) >= dt;
            // Bodies this far apart cannot touch.
            if (holdsA && holdsB || a.Pos.DistanceSquaredTo(b.Pos) > (2 * (WolfNose + WolfHalfWidth)) * (2 * (WolfNose + WolfHalfWidth))) continue;
            var (aTail, aNose) = Near(a, at, aroundFire); var (bTail, bNose) = Near(b, at, aroundFire);
            var (onA, onB) = Closest(aTail, aNose, bTail, bNose);
            float overlap = 2 * WolfHalfWidth - onA.DistanceTo(onB);
            if (overlap <= 0) continue;
            var apart = onA.DistanceSquaredTo(onB) > 1e-6f ? (onA - onB).Normalized() : (a.Pos - b.Pos).LengthSquared() > 1e-6f ? (a.Pos - b.Pos).Normalized() : Vector2.Right;
            var push = apart * Math.Min(overlap / 2, dt * SideStepSpeed);
            if (!holdsA) Shove(a, holdsB ? push * 2 : push);
            if (!holdsB) Shove(b, holdsA ? -push * 2 : -push);
        }
    }

    /// <summary>
    /// Where the body of a wolf at a player runs: toward them for one closing in, and along its own way for one that
    /// follows them round, so two going opposite ways pass side by side.
    /// </summary>
    private static (Vector2 Tail, Vector2 Nose) Near(Wolf wolf, Vector2 player, bool aroundFire) =>
        aroundFire && !wolf.IgnoresFire || wolf.Following || wolf.Circle != 0 || Holds(wolf) ? Body(wolf) : Body(wolf, player);

    /// <summary>
    /// Whether a wolf holds the player, reels from a hit or is committed to a move and cannot be pushed aside.
    /// </summary>
    private static bool Holds(Wolf wolf) => wolf.Tugging || wolf.Side != 0 || wolf.Pinning || wolf.Stagger > 0
        || wolf.Threaten > 0 || WolfCounter.Active(wolf) || WolfSnap.Active(wolf) || wolf.Recover > 0 || wolf.Skid > 0;

    /// <summary>Whether a leap can finish without landing in another committed wolf's body.</summary>
    internal bool HasLandingRoom(Wolf wolf, Vector2 at, float heading) {
        const float width = 2 * WolfHalfWidth;
        const float far = 2 * WolfNose + width;
        foreach (var other in world.S.Wolves) {
            if (other == wolf || other.CaveFloor != wolf.CaveFloor || !Holds(other)) continue;
            var there = WolfSnap.Active(other) ? other.SnapTo : other.Pos;
            if (there.DistanceSquaredTo(at) < far * far
                && DistanceBetween(at, heading, there, other.Facing) < width * width)
                return false;
        }
        return true;
    }

    /// <summary>Squared distance between a proposed wolf body and the body of a packmate.</summary>
    internal static float DistanceBetween(Vector2 at, float heading, Wolf other) =>
        DistanceBetween(at, heading, other.Pos, other.Facing);

    private static float DistanceBetween(Vector2 at, float heading, Vector2 there, float otherHeading) {
        var ahead = Vector2.FromAngle(heading);
        var otherAhead = Vector2.FromAngle(otherHeading);
        var (a, b) = Closest(at - ahead * WolfTail, at + ahead * WolfNose,
            there - otherAhead * WolfTail, there + otherAhead * WolfNose);
        return a.DistanceSquaredTo(b);
    }

    /// <summary>The nearest points to each other on two line segments, from <paramref name="a0"/> to <paramref name="a1"/> and <paramref name="b0"/> to <paramref name="b1"/>.</summary>
    private static (Vector2 OnA, Vector2 OnB) Closest(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1) {
        Vector2 da = a1 - a0, db = b1 - b0, r = a0 - b0;
        float aa = da.Dot(da), bb = db.Dot(db), ab = da.Dot(db), ar = da.Dot(r), br = db.Dot(r), denominator = aa * bb - ab * ab;
        float s = denominator > 1e-8f ? Math.Clamp((ab * br - ar * bb) / denominator, 0, 1) : 0;
        float t = Math.Clamp((ab * s + br) / bb, 0, 1);
        s = Math.Clamp((ab * t - ar) / aa, 0, 1);
        return (a0 + da * s, b0 + db * t);
    }
}
