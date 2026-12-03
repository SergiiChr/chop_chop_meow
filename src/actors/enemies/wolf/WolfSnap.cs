using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The wolf leads the player on the run and bites where its jaws close as it lands.</summary>
public sealed class WolfSnap(World world) {
    /// <summary>How near a wolf has to be to start a snap, in metres.</summary>
    public const float Trigger = 1.45f;
    /// <summary>Seconds in the last stride and seconds in the air for an ordinary snap.</summary>
    public const float Windup = .3f, Flight = .24f;
    /// <summary>Seconds spent planted after a miss.</summary>
    public const float MissRecovery = .55f;
    /// <summary>Seconds after a snap before the wolf can start another.</summary>
    public const float Rest = .6f;
    /// <summary>How far ahead of its feet a wolf's jaws close, in metres.</summary>
    public const float JawsAhead = .85f, ThroatJawsAhead = .47f;
    /// <summary>The reach of the closing jaws and the player's body at bite height, in metres.</summary>
    public const float Reach = .22f;
    private const float NearSide = .12f, ShortestHop = .08f, GroundStep = .1f;

    internal const float ThroatLandingGap = ThroatJawsAhead + NearSide;
    private const float BiteLandingGap = JawsAhead + NearSide;

    public static bool Active(Wolf wolf) => wolf.Snap > 0 || wolf.Leap > 0;
    internal static bool Landed(Wolf wolf, bool wasAttacking) => wasAttacking && !Active(wolf) && wolf.Attack > 0;
    public static float Remaining(Wolf wolf) => wolf.Leap > 0 ? wolf.Leap : wolf.Snap;
    public static float FlightOf(Wolf wolf) => wolf.Leap > 0 ? World.LeapSeconds : Flight;
    public static bool Winding(Wolf wolf) => Remaining(wolf) > FlightOf(wolf);
    public static bool InAir(Wolf wolf) => Active(wolf) && !Winding(wolf);

    /// <summary>
    /// A wolf within reach starts a snap. While another wolf tugs its player it takes an arm instead,
    /// or waits beside the player with both arms taken.
    /// </summary>
    internal void Start(Wolf wolf, Vector2 course) {
        if (world.DoorTug.TakeSide(wolf) || world.DoorTug.Tugged || world.Downed || wolf.Attack > 0) return;
        var mark = BitePosition();
        float gap = wolf.Pos.DistanceTo(mark);
        // Up against the player it first backs up far enough to leap.
        float minimum = world.S.Actor.Door == Doorway.None ? BiteLandingGap : JawsAhead + ShortestHop - Reach * .6f;
        if (gap >= Trigger || gap < minimum) return;
        Commit(wolf, mark, course, throat: false);
    }

    internal bool Commit(Wolf wolf, Vector2 mark, Vector2 course, bool throat) {
        var toward = mark - wolf.Pos;
        float gap = toward.Length();
        // Aim along the course the player is already taking, allowing for them to accelerate to a sprint.
        // Looking ahead by at least gap / jogging speed keeps a straight runner within sideways reach.
        float duration = Windup + (throat ? World.LeapSeconds : Flight);
        float jog = JogSpeed, leadTime = Math.Max(duration, gap / jog);
        float sprint = world.Data.MoveSpeed(true) * world.FoodEffects.SprintMultiplier;
        var bearing = toward.Normalized();
        // Meet an oncoming runner while the sideways part of their sprint is slow enough to follow.
        bool oncoming = Oncoming(bearing, course, sprint, jog);
        var aim = oncoming ? toward : toward + course * (sprint * leadTime);
        float landingGap = throat ? ThroatLandingGap : BiteLandingGap;
        float heading = aim.LengthSquared() > 1e-6f ? aim.Angle() : wolf.Heading;
        if (world.S.Actor.Door != Doorway.None) landingGap = Math.Min(landingGap, gap - ShortestHop);
        var landing = mark - Vector2.FromAngle(heading) * landingGap;
        // A lunge never carries a wolf up or down a ledge: it jumps those first.
        if (!world.WolfBodies.HasLandingRoom(wolf, landing, heading) || !world.WolfJumps.SameLevel(wolf.Pos, mark) ||
            !world.WolfJumps.SameLevel(wolf.Pos, landing)) return false;
        wolf.Heading = heading;
        wolf.SnapTo = landing;
        // If the runner will reach the jaws during the last stride, spring straight from the chase.
        if (oncoming && gap - landingGap <= world.PlayerSpeed * Windup)
            duration = throat ? World.LeapSeconds : Flight;
        if (throat) wolf.Leap = duration;
        else wolf.Snap = duration;
        return true;
    }

    /// <summary>Spends the last part of the countdown in flight. Ground or buildings can cut the leap short.</summary>
    internal void Tick(Wolf wolf, float dt, Vector2 course) {
        bool throat = wolf.Leap > 0;
        float flight = FlightOf(wolf), left = Remaining(wolf), next = Math.Max(0, left - dt);
        var landing = wolf.SnapTo;
        var ahead = Vector2.FromAngle(wolf.Heading);
        float landingGap = throat ? ThroatLandingGap : BiteLandingGap;
        var mark = BitePosition();
        float gap = (landing - wolf.Pos).Dot(ahead);
        float jog = JogSpeed;
        bool approaching = Oncoming(ahead, course, world.PlayerSpeed, jog) && (mark - wolf.Pos).Dot(course) < 0;
        if (approaching && gap > .001f && world.S.Actor.Door == Doorway.None) {
            // An oncoming player closes part of the gap, so the wolf arrives sooner at the same forward pace.
            float incoming = Math.Max(0, (landing - mark).Dot(ahead) + landingGap);
            next = Math.Max(0, next - left * incoming / gap);
        }
        float trackTime = dt;
        if (next == 0 && world.PlaceBiteTarget != null) {
            var before = world.Player;
            world.PlaceBiteTarget(world.S.Actor);
            // The newest report can put several frames of travel into the landing tick.
            trackTime += Math.Min(flight, before.DistanceTo(world.Player) / world.PlayerSpeed);
        }
        if (world.S.Actor.Door == Doorway.None) Track(wolf, ahead, landingGap, approaching, jog, trackTime);
        // Keep pace with the moving landing spot and close the remaining gap over the last stride and flight.
        var stepTo = wolf.SnapTo + (wolf.Pos - landing) * (next / left);
        // The runner can cover the last few centimetres between ticks while already within biting reach.
        if (approaching && next == 0 && gap > 0)
            stepTo -= ahead * Math.Min(0, (stepTo - wolf.Pos).Dot(ahead));
        // The landing can move as the prey runs. A snap still stops at any ledge along its path.
        if (world.WolfJumps.SameLevel(wolf.Pos, stepTo)) wolf.Pos = ClearTo(wolf.Pos, stepTo);
        if (wolf.Pos != stepTo) wolf.SnapTo = wolf.Pos;
        if (throat) wolf.Leap = next;
        else wolf.Snap = next;
        if (next == 0) Land(wolf, throat);
    }

    /// <summary>The acting player's speed without Shift where they stand, faster on gravel.</summary>
    private float JogSpeed => world.Data.WalkSpeed * world.GravelPaths.SpeedAt(world.Player);

    private static bool Oncoming(Vector2 bearing, Vector2 course, float speed, float jog) =>
        bearing.Dot(course) < 0 && Math.Abs(bearing.Cross(course)) * speed <= jog;

    /// <summary>
    /// The wolf can extend its leap along its bearing at a gallop, or shorten it as fast for an oncoming runner, but can only
    /// adjust across it at a jog.
    /// </summary>
    private void Track(Wolf wolf, Vector2 ahead, float landingGap, bool approaching, float jog, float dt) {
        var offset = world.Player - (wolf.SnapTo + ahead * landingGap);
        if (offset.LengthSquared() < 1e-8f) return;
        float along = offset.Dot(ahead);
        var forward = ahead * (approaching ? along : Math.Max(0, along));
        var landing = wolf.SnapTo + forward.LimitLength(world.WolfHunt.ChaseSpeed * dt)
            + (offset - forward).LimitLength(jog * dt);
        if (world.WolfBodies.HasLandingRoom(wolf, landing, wolf.Heading)) wolf.SnapTo = landing;
    }

    /// <summary>Checks each stretch of the leap in short steps so a wall stops it.</summary>
    internal Vector2 ClearTo(Vector2 from, Vector2 to, Thing? cabin = null) {
        int steps = Math.Max(1, (int)MathF.Ceiling(from.DistanceTo(to) / GroundStep));
        var last = from;
        for (int i = 1; i <= steps; i++) {
            var at = i == steps ? to : from.Lerp(to, (float)i / steps);
            var except = cabin != null && DoorwayPath.OnSteps(cabin, at) ? cabin : null;
            if (!world.CanStand(at, except)) break;
            last = at;
        }
        return last;
    }

    /// <summary>Where the acting player stands on screen, including while stepping onto a cabin's threshold.</summary>
    internal Vector2 BitePosition() {
        var p = world.S.Actor;
        return DoorwayPath.UsesBody(p.Door) ? p.DoorBody : p.Pos;
    }

    private void Land(Wolf wolf, bool throat) {
        wolf.Attack = Rest;
        var mark = BitePosition();
        var jaws = wolf.Pos + Vector2.FromAngle(wolf.Heading) * (throat ? ThroatJawsAhead : JawsAhead);
        var steps = DoorwayPath.UsesBody(world.S.Actor.Door) ? world.Find(world.S.Actor.DoorCabin) : null;
        bool hit = !world.Downed && !world.DoorTug.Tugged && jaws.DistanceSquaredTo(mark) <= Reach * Reach &&
            world.WolfJumps.SameLevel(wolf.Pos, mark) && ClearTo(wolf.Pos, mark, steps) == mark;
        if (!hit) {
            wolf.Recover = MissRecovery;
            if (wolf.Aggressive) world.WolfHunt.CircleOnMiss(wolf);
            return;
        }
        bool pins = throat && !world.FireDeters(wolf, world.Player);
        if (!pins) world.HurtByWolf(wolf.Pos, mark, world.Data.WolfBite, throat ? 1.37f : .78f);
        if (world.DoorTug.TugOut(wolf) || !pins) world.Play("wolf_bite", mark);
        else world.WolfHunt.Pin(wolf);
    }
}
