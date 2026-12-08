using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A wolf's bite: it snarls and picks where its jaws will close, ahead of a player on the run, takes a last stride and
/// leaps there without following them any more.
/// </summary>
public sealed class WolfSnap(World world) {
    /// <summary>How near a wolf has to be to start a snap, in metres.</summary>
    public const float Trigger = 1.45f;
    /// <summary>Seconds in the last stride and seconds in the air for an ordinary snap.</summary>
    public const float Windup = .5f, Flight = .24f;
    /// <summary>
    /// Seconds a miss costs the wolf: its run carries it on in one bound past where it bit (<see cref="MissBound"/>), and it
    /// then stands staggering (<see cref="MissStagger"/>).
    /// </summary>
    public const float MissBound = .25f, MissStagger = .6f, MissRecovery = MissBound + MissStagger;
    /// <summary>How far the bound after a miss carries the wolf, in metres: its whole body past where it bit.</summary>
    public const float MissBoundLength = 1.6f;
    /// <summary>Seconds after a snap before the wolf can start another.</summary>
    public const float Rest = .6f;
    /// <summary>How far ahead of its feet a wolf's jaws close, in metres.</summary>
    public const float JawsAhead = .85f, ThroatJawsAhead = .47f;
    /// <summary>The reach of the closing jaws and the player's body at bite height, in metres.</summary>
    public const float Reach = .22f;
    private const float NearSide = .12f, ShortestHop = .08f, GroundStep = .1f;
    /// <summary>The least seconds from the snarl to the bite, for a player who runs into the jaws.</summary>
    private const float ShortestBite = .05f;
    /// <summary>The metres of a short leap a wolf covers in the air rather than in its last stride.</summary>
    private const float Spring = 1;
    /// <summary>
    /// Seconds of a player's run their window's reports can be ahead of or behind the server's clock.
    /// The wolf lands that much further or shorter along the way they ran, so a straight runner is bitten whenever
    /// their reports arrive.
    /// </summary>
    private const float ReportGive = .1f;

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
        float gap = wolf.Pos.DistanceTo(BitePosition());
        // Up against the player it first backs up far enough to leap.
        float minimum = world.S.Actor.Door == Doorway.None ? BiteLandingGap : JawsAhead + ShortestHop - Reach * .6f;
        if (gap >= Trigger || gap < minimum) return;
        Commit(wolf, course, throat: false);
    }

    /// <summary>
    /// The wolf snarls and picks its landing: where a player who keeps the <paramref name="course"/> and pace they have
    /// now will be when its jaws close.
    /// </summary>
    internal bool Commit(Wolf wolf, Vector2 course, bool throat) {
        bool outside = world.S.Actor.Door == Doorway.None;
        // Reckon from where the player's own window last had them, not from the server's glide behind it.
        if (outside) world.PlaceBiteTarget?.Invoke(world.S.Actor);
        var mark = BitePosition();
        var run = outside ? course * world.PlayerSpeed : Vector2.Zero;
        float duration = Windup + (throat ? World.LeapSeconds : Flight);
        float landingGap = throat ? ThroatLandingGap : BiteLandingGap;
        // A runner coming at it would be inside its leap or past it by then: it bites as they come within its jaws.
        if (run != Vector2.Zero)
            duration = Math.Min(duration, Math.Max(ShortestBite, SecondsToComeWithin(landingGap + ShortestHop, mark - wolf.Pos, run)));
        var aim = mark + run * duration;
        var toward = aim - wolf.Pos;
        float heading = toward.LengthSquared() > 1e-6f ? toward.Angle() : wolf.Heading;
        // With the player nearer than a full leap, it hops as far as it can and still closes its jaws on them.
        var landing = aim - Vector2.FromAngle(heading) * Math.Min(landingGap, Math.Max(0, toward.Length() - ShortestHop));
        // A lunge never carries a wolf up or down a ledge: it jumps those first.
        if (!world.WolfBodies.HasLandingRoom(wolf, landing, heading) || !world.WolfJumps.SameLevel(wolf.Pos, mark) ||
            !world.WolfJumps.SameLevel(wolf.Pos, landing)) return false;
        wolf.Heading = heading;
        wolf.SnapTo = landing;
        wolf.SnapAim = aim;
        wolf.SnapGive = run * ReportGive;
        wolf.SnapStretch = wolf.SnapStood = 0; wolf.SnapSeen = mark;
        if (throat) wolf.Leap = duration;
        else wolf.Snap = duration;
        world.Play("wolf_snarl", wolf.Pos);
        return true;
    }

    /// <summary>
    /// The seconds until a player <paramref name="from"/> the wolf, running at <paramref name="run"/>, is within
    /// <paramref name="range"/> of it; endless for one whose way never comes that near.
    /// </summary>
    private static float SecondsToComeWithin(float range, Vector2 from, Vector2 run) {
        float pace = run.LengthSquared(), closing = -from.Dot(run), outside = from.LengthSquared() - range * range;
        if (outside <= 0) return 0;
        float reached = closing * closing - pace * outside;
        return closing <= 0 || reached < 0 ? float.PositiveInfinity : (closing - MathF.Sqrt(reached)) / pace;
    }

    /// <summary>Takes the wolf through its last stride and its leap to the landing it picked. Ground or buildings can cut the leap short.</summary>
    internal void Tick(Wolf wolf, float dt) {
        bool throat = wolf.Leap > 0;
        float left = Remaining(wolf), next = Math.Max(0, left - dt);
        if (next <= FlightOf(wolf)) LandOnTheirWay(wolf, next);
        var behind = wolf.Pos - wolf.SnapTo;
        float gap = behind.Length(), stride = left - FlightOf(wolf);
        var stepTo = wolf.SnapTo;
        // A hair of stride left by rounding is flight.
        if (next > 0 && stride <= 1e-4f) stepTo += behind * (next / left);
        else if (next > 0 && gap > 0) {
            // It closes the gap evenly over the last stride and the flight, but keeps a spring's length for the flight:
            // near its landing it gathers where it stands and covers the whole gap in the air.
            float kept = Math.Max(gap * (left - stride) / left, Math.Min(gap, Spring));
            stepTo = wolf.Pos - behind * ((gap - kept) / gap * Math.Min(1, dt / stride));
        }
        // A snap stops at any ledge along its path.
        if (world.WolfJumps.SameLevel(wolf.Pos, stepTo)) wolf.Pos = ClearTo(wolf.Pos, stepTo);
        if (wolf.Pos != stepTo) wolf.SnapTo = wolf.Pos;
        // Its jaws, open from the snarl on, close on a player who stands in their way, such as one who stopped short of where it aimed.
        bool passing = Passes(wolf, throat, dt) && next > 0;
        if (passing) next = 0;
        if (throat) wolf.Leap = next;
        else wolf.Snap = next;
        if (passing) { wolf.Attack = Rest; Bite(wolf, throat, BitePosition()); } else if (next == 0) Land(wolf, throat);
    }

    /// <summary>
    /// Seconds a player has to have stood on one spot to count as standing in the way of a leap: longer than the gap
    /// between two of their window's reports, so a runner between reports does not count.
    /// </summary>
    private const float StoodSeconds = .12f;

    /// <summary>
    /// Whether the wolf's jaws have come level with or gone over a player who stands still within their reach to either
    /// side, with nothing between them. Called every tick of a snap, it also keeps count of how long the player has stood.
    /// </summary>
    private bool Passes(Wolf wolf, bool throat, float dt) {
        if (world.S.Actor.Door != Doorway.None || world.Downed || world.DoorTug.Tugged) return false;
        // Where the player's own window last had them, as the bite itself goes by.
        world.PlaceBiteTarget?.Invoke(world.S.Actor);
        var mark = BitePosition();
        wolf.SnapStood = mark.DistanceSquaredTo(wolf.SnapSeen) < 1e-4f ? wolf.SnapStood + dt : 0;
        wolf.SnapSeen = mark;
        var ahead = Vector2.FromAngle(wolf.Heading);
        float reach = throat ? ThroatJawsAhead : JawsAhead;
        // Anywhere from its jaws back to its chest counts: it snaps at what it runs over.
        var off = mark - wolf.Pos;
        return wolf.SnapStood >= StoodSeconds && off.Dot(ahead) >= 0 && off.Dot(ahead) <= reach && Math.Abs(off.Cross(ahead)) <= Reach
            && world.WolfJumps.SameLevel(wolf.Pos, mark) && ClearTo(wolf.Pos, mark) == mark;
    }

    /// <summary>
    /// In the air, with <paramref name="left"/> seconds to go, the wolf takes the player's newest report and aims to come
    /// down a little further or shorter along its own leap, as far as that follows the way they were running.
    /// It keeps to the one line from where it sprang, facing along it, and never drifts to the side.
    /// </summary>
    private void LandOnTheirWay(Wolf wolf, float left) {
        if (world.S.Actor.Door != Doorway.None) return;
        world.PlaceBiteTarget?.Invoke(world.S.Actor);
        float give = wolf.SnapGive.Length();
        if (give == 0) return;
        var way = wolf.SnapGive / give;
        var ahead = Vector2.FromAngle(wolf.Heading);
        var expected = wolf.SnapAim - wolf.SnapGive * (left / ReportGive);
        float stretch = Math.Clamp((world.Player - expected).Dot(way), -give, give) * way.Dot(ahead);
        var landing = wolf.SnapTo + ahead * (stretch - wolf.SnapStretch);
        // It never comes back along its leap.
        landing += ahead * Math.Max(0, (wolf.Pos - landing).Dot(ahead));
        if (!world.WolfBodies.HasLandingRoom(wolf, landing, wolf.Heading)) return;
        wolf.SnapTo = landing; wolf.SnapStretch = stretch;
    }

    /// <summary>Seconds a wolf whose bite landed skids on along its leap before it can turn, and the metres it skids.</summary>
    public const float SkidSeconds = .3f, SkidLength = .15f;

    /// <summary>Carries a wolf whose bite landed on along its leap, slowing to a stop, as far as the ground lets it.</summary>
    internal void Skid(Wolf wolf, float dt) {
        // It slows evenly, so it covers the skid's length from twice its mean pace down to nothing.
        float pace = 2 * SkidLength / SkidSeconds * (wolf.Skid / SkidSeconds);
        var to = wolf.Pos + Vector2.FromAngle(wolf.Heading) * (pace * Math.Min(dt, wolf.Skid));
        if (world.WolfJumps.SameLevel(wolf.Pos, to)) wolf.Pos = ClearTo(wolf.Pos, to);
        wolf.Skid = Math.Max(0, wolf.Skid - dt);
    }

    /// <summary>Whether a wolf that missed is still in the bound that carries it past where it bit.</summary>
    public static bool Bounding(Wolf wolf) => wolf.Recover > MissStagger;

    /// <summary>Takes a wolf that missed on past where it bit, as far as the ground lets it, then holds it while it staggers.</summary>
    internal void Recover(Wolf wolf, float dt) {
        if (Bounding(wolf)) {
            float seconds = Math.Min(dt, wolf.Recover - MissStagger);
            var to = wolf.Pos + Vector2.FromAngle(wolf.Heading) * (MissBoundLength / MissBound * seconds);
            if (world.WolfJumps.SameLevel(wolf.Pos, to)) wolf.Pos = ClearTo(wolf.Pos, to);
        }
        wolf.Recover = Math.Max(0, wolf.Recover - dt);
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
        var ahead = Vector2.FromAngle(wolf.Heading);
        float reach = throat ? ThroatJawsAhead : JawsAhead;
        var jaws = wolf.Pos + ahead * reach;
        var steps = DoorwayPath.UsesBody(world.S.Actor.Door) ? world.Find(world.S.Actor.DoorCabin) : null;
        var from = mark - wolf.Pos;
        // A player who ran at the wolf is also bitten anywhere between its chest and its jaws.
        bool ranIn = wolf.SnapGive.Dot(ahead) < 0 && Math.Abs(from.Cross(ahead)) <= Reach && from.Dot(ahead) >= 0 && from.Dot(ahead) <= reach;
        // A runner's reports can be a little ahead of or behind the server's clock: across the wolf's leap, where it cannot
        // lengthen it to meet them, its jaws still catch one that far along the way they ran.
        var off = mark - jaws;
        float give = wolf.SnapGive.Length();
        if (give > 0) {
            var way = wolf.SnapGive / give;
            float slack = give * Math.Abs(way.Cross(ahead));
            off -= way * Math.Clamp(off.Dot(way), -slack, slack);
        }
        bool hit = !world.Downed && !world.DoorTug.Tugged && (ranIn || off.LengthSquared() <= Reach * Reach) &&
            world.WolfJumps.SameLevel(wolf.Pos, mark) && ClearTo(wolf.Pos, mark, steps) == mark;
        if (!hit) {
            wolf.Recover = MissRecovery;
            if (wolf.Aggressive) world.WolfHunt.CircleOnMiss(wolf);
            return;
        }
        Bite(wolf, throat, mark);
    }

    /// <summary>The wolf's jaws close on the player at <paramref name="mark"/>: a bite, a hold at a cabin's door, or a pin by the throat.</summary>
    private void Bite(Wolf wolf, bool throat, Vector2 mark) {
        bool pins = throat && !world.FireDeters(wolf, world.Player);
        if (!pins) world.HurtByWolf(wolf.Pos, mark, world.Data.WolfBite, throat ? 1.37f : .78f);
        if (world.DoorTug.TugOut(wolf)) world.Play("wolf_bite", mark);
        else if (pins) world.WolfHunt.Pin(wolf);
        else { world.Play("wolf_bite", mark); wolf.Skid = SkidSeconds; }
    }
}
