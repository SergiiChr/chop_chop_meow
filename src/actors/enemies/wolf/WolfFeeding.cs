using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where wolves in <paramref name="world"/> stand to feed on a body lying on its back: at any part of it, its sides, its
/// head or its feet, facing in to it, on their own side of it where there is room, each with its body clear of every
/// other wolf at the same body, the one pinning it included.
/// The game walks each feeding wolf there and the view draws it there (<see cref="FeedingSpots"/>).
/// </summary>
public sealed class WolfFeeding(World world) {
    /// <summary>How many steps along each side of a lying body, feet to throat, a feeding wolf chooses among.</summary>
    public const int Spots = 20;
    /// <summary>How many spots go round the head, and round the feet, from beside one side round to the other.</summary>
    public const int EndSpots = 5;
    /// <summary>How many spots a feeding wolf chooses among at a body: along each side, then round the feet, then round the head.</summary>
    public const int AllSpots = 2 * (Spots + 1) + 2 * EndSpots;
    /// <summary>
    /// How far out from the middle of a body lying on its back the side of its trunk and of its legs are, where a feeding
    /// wolf's jaws close, and the share of the way from the feet to the throat where the legs end.
    /// </summary>
    public const float TrunkSide = .17f, LegSide = .15f, LegsEnd = .45f;
    /// <summary>
    /// How far past the throat of a lying body the top of its head is, and how far round the head and round the feet are
    /// from their middles, in metres.
    /// </summary>
    public const float HeadPast = .25f, HeadRound = .1f, FeetRound = .1f;
    /// <summary>How far round from the end of the body, either way, the outermost spots round the head and the feet are, in degrees.</summary>
    private const float EndTurn = 60;
    /// <summary>How far ahead of its middle a feeding wolf's jaws are as it tears, in metres (<see cref="WolfModel.FeedingBite"/>).</summary>
    public const float BiteAhead = .588f;
    /// <summary>How many metres further off a spot on the far side of the body counts than one on the wolf's own side.</summary>
    internal const float AcrossTheBody = 1;

    /// <summary>
    /// The space a feeding wolf takes up through its pulls, and a wolf pinning a player on their back: spheres ahead of
    /// where it stands, to either side and up, with their radius, in metres, measured on its model
    /// (<see cref="WolfModel.FeedingVolumes"/>). They leave out a pinning wolf's forelegs, which stand on the chest of the
    /// player under it.
    /// </summary>
    public static readonly (float Ahead, float Aside, float Up, float Radius)[] FeederSpace = [
        (.569f, 0, .363f, .178f), (.453f, 0, .473f, .159f), (.338f, 0, .584f, .166f), (.289f, 0, .543f, .212f), (.152f, 0, .571f, .231f),
        (-.093f, 0, .582f, .221f), (-.339f, 0, .594f, .231f), (-.458f, 0, .595f, .225f),
        (.329f, .095f, .27f, .091f), (.329f, -.095f, .27f, .091f), (.43f, .106f, .035f, .052f), (.43f, -.106f, .035f, .052f),
        (-.371f, .094f, .295f, .098f), (-.371f, -.094f, .295f, .098f), (-.34f, .104f, .035f, .052f), (-.34f, -.104f, .035f, .052f)
    ], PinnerSpace = [
        (.55f, 0, .23f, .06f), (.453f, 0, .369f, .113f), (.356f, 0, .508f, .167f), (.306f, 0, .469f, .217f), (.17f, 0, .503f, .24f),
        (-.083f, 0, .541f, .235f), (-.335f, 0, .58f, .242f), (-.453f, 0, .6f, .225f),
        (-.373f, .148f, .293f, .104f), (-.373f, -.148f, .293f, .104f), (-.343f, .201f, .036f, .071f), (-.343f, -.201f, .036f, .071f)
    ];

    /// <summary>
    /// Where a body that went over backward at <paramref name="at"/>, having faced <paramref name="toward"/>, has its feet,
    /// and the way from there to its throat, once it lies (<see cref="Knockdown"/>).
    /// </summary>
    public static (Vector2 Feet, Vector2 Length) Lying(Vector2 at, Vector2 toward) {
        var feet = at + toward * Knockdown.KnockDownSlide;
        var throat = Knockdown.Throat(Vector3.Zero, toward, float.PositiveInfinity);
        return (feet, at + new Vector2(throat.X, throat.Z) - feet);
    }

    /// <summary>The spot <paramref name="along"/> steps of <see cref="Spots"/> from the feet to the throat on a lying body's <see cref="BodySide"/> <paramref name="side"/>.</summary>
    public static int SideSpot(int along, int side) => 2 * along + (side == BodySide.Left ? 0 : 1);

    /// <summary>
    /// Where on a lying <paramref name="body"/> a wolf at <paramref name="spot"/> bites, and the way in to the body that it
    /// faces: perpendicular to a side, or toward the middle of the head or the feet.
    /// </summary>
    public static (Vector2 Bite, Vector2 In) Spot((Vector2 Feet, Vector2 Length) body, int spot) {
        if (spot < 2 * (Spots + 1)) {
            float share = spot / 2 / (float)Spots;
            // A player on their back fell from facing the way their feet now point.
            var outward = BodySide.Out(-body.Length, spot % 2 == 0 ? BodySide.Left : BodySide.Right);
            // The legs are narrower than the trunk.
            return (body.Feet + body.Length * share + outward * (share < LegsEnd ? LegSide : TrunkSide), -outward);
        }
        int end = spot - 2 * (Spots + 1);
        bool head = end >= EndSpots;
        var along = body.Length.Normalized();
        var middle = head ? body.Feet + body.Length + along * (HeadPast - HeadRound) : body.Feet + along * FeetRound;
        var away = (head ? along : -along).Rotated(Mathf.DegToRad(EndTurn * (2f * (end % EndSpots) / (EndSpots - 1) - 1)));
        return (middle + away * (head ? HeadRound : FeetRound), -away);
    }

    /// <summary>Where a wolf feeding at <paramref name="spot"/> on a lying <paramref name="body"/> stands, with its jaws on it, and the way it faces as an angle on the ground.</summary>
    public static (Vector2 At, float Facing) Seat((Vector2 Feet, Vector2 Length) body, int spot) {
        var (bite, inward) = Spot(body, spot);
        return (bite - inward * BiteAhead, inward.Angle());
    }

    /// <summary>The lying body a wolf feeds on, or null: the player it pinned or the pack downed, or the body it came to eat.</summary>
    internal (Vector2 Feet, Vector2 Length)? BodyOf(Wolf wolf) =>
        wolf.Mode == WolfMode.Geologist && world.GeologicalSurveys.Visit is { Geologist: Worker visitor, Escape: { PinYaw: not null } escape }
            ? Lying(visitor.Pos, escape.Toward)
        : world.PlayerById(wolf.Target) is { Mauled: true, RespawnIn: <= 0 } prey ? Lying(prey)
        : world.Find(wolf.Meal) is { HumanCorpse: not null } body ? Lying(body) : null;

    /// <summary>Where a player the pack pinned or downed lies.</summary>
    private static (Vector2 Feet, Vector2 Length) Lying(PlayerState prey) =>
        Lying(prey.Pos, prey.DownedToward != Vector2.Zero ? prey.DownedToward : Vector2.Down);

    /// <summary>Where a body lies.</summary>
    private (Vector2 Feet, Vector2 Length) Lying(Thing body) {
        var corpse = body.HumanCorpse!.Value;
        // A body drawn only once its player respawns lies where they lay; one drawn at once falls clear of the box.
        var landing = corpse.VisibleAfter > 0 ? Vector3.Zero : world.CombatCorpses.Landing(body, corpse.FallYaw);
        return Lying(body.Pos + new Vector2(landing.X, landing.Z), -Vector2.FromAngle(corpse.FallYaw));
    }

    /// <summary>The way out from the middle of a lying <paramref name="body"/> past a wolf at <paramref name="at"/>, as an angle on the ground, which takes it clear of the body.</summary>
    internal static float AwayFrom((Vector2 Feet, Vector2 Length) body, Vector2 at) => (at - body.Feet - body.Length / 2).Angle();

    /// <summary>Whether a spot is left round a pinned player for a wolf to feed at, clear of every wolf already at them.</summary>
    internal bool RoomAt(Wolf wolf, PlayerState prey) => Nearest(wolf, prey.Id, 0, Lying(prey)) >= 0;

    /// <summary>Whether a spot is left round a body for a wolf to feed at, clear of every wolf already at it.</summary>
    internal bool RoomAt(Wolf wolf, Thing body) => Nearest(wolf, 0, body.Id, Lying(body)) >= 0;

    /// <summary>
    /// Keeps a wolf's spot at the lying <paramref name="body"/> it feeds on while that stays free, or gives it the nearest
    /// free one; returns whether it has one.
    /// </summary>
    internal bool TakeSpot(Wolf wolf, (Vector2 Feet, Vector2 Length) body) {
        if (wolf.FeedSpot == 0 || !Free(wolf, wolf.Target, wolf.Meal, body, wolf.FeedSpot - 1)) wolf.FeedSpot = Nearest(wolf, wolf.Target, wolf.Meal, body) + 1;
        return wolf.FeedSpot != 0;
    }

    /// <summary>
    /// Walks a wolf <paramref name="step"/> metres toward the spot it took at a lying <paramref name="body"/>
    /// (<see cref="TakeSpot"/>), and faces it in once there; returns whether it is.
    /// </summary>
    internal static bool Seat(Wolf wolf, (Vector2 Feet, Vector2 Length) body, float step) {
        var (at, facing) = Seat(body, wolf.FeedSpot - 1);
        wolf.Pos = wolf.Pos.MoveToward(at, step);
        if (wolf.Pos != at) return false;
        wolf.Heading = facing;
        return true;
    }

    /// <summary>
    /// The free spot nearest the wolf at the body of the player with id <paramref name="target"/> or the body with id
    /// <paramref name="meal"/>, on the wolf's own side of it unless that is full, or -1 when none is free.
    /// </summary>
    private int Nearest(Wolf wolf, int target, int meal, (Vector2 Feet, Vector2 Length) body) {
        int near = BodySide.Of(body.Feet, -body.Length, wolf.Pos);
        int best = -1;
        float closest = float.PositiveInfinity;
        for (int spot = 0; spot < AllSpots; spot++) {
            var at = Seat(body, spot).At;
            float away = at.DistanceTo(wolf.Pos) + (BodySide.Of(body.Feet, -body.Length, at) == near ? 0 : AcrossTheBody);
            if (away < closest && Free(wolf, target, meal, body, spot)) { closest = away; best = spot; }
        }
        return best;
    }

    /// <summary>
    /// Whether a wolf feeding at a spot would keep its body clear of every other wolf pinning or feeding at the same body:
    /// the player with id <paramref name="target"/>, or the body with id <paramref name="meal"/>.
    /// It goes by where a pinning wolf stands once the player lies, so the spot stays free as they go over.
    /// </summary>
    private bool Free(Wolf wolf, int target, int meal, (Vector2 Feet, Vector2 Length) body, int spot) {
        var (at, facing) = Seat(body, spot);
        foreach (var other in world.S.Wolves) {
            if (other == wolf || other.CaveFloor != wolf.CaveFloor || (meal != 0 ? other.Meal != meal : other.Target != target || other.Meal != 0)) continue;
            if (other.Pinning) {
                var (pinner, pinnerFacing) = Pinning(other, body);
                if (Overlap(at, facing, FeederSpace, pinner, pinnerFacing, PinnerSpace)) return false;
            } else if (other.FeedSpot != 0) {
                var (theirs, theirFacing) = Seat(body, other.FeedSpot - 1);
                if (Overlap(at, facing, FeederSpace, theirs, theirFacing, FeederSpace)) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Where a wolf pinning a player stands once they lie on their back as <paramref name="body"/>, and the way it faces:
    /// with its jaws on their throat, over their chest or from the side it lunged from (<see cref="WolfHunt.PinReach"/>).
    /// </summary>
    private static (Vector2 At, float Facing) Pinning(Wolf pinner, (Vector2 Feet, Vector2 Length) body) {
        var from = pinner.LungeFrom != Vector2.Zero ? pinner.LungeFrom : -body.Length.Normalized();
        return (body.Feet + body.Length + from * WolfHunt.PinReach, (-from).Angle());
    }

    /// <summary>Whether two wolves standing at <paramref name="a"/> and <paramref name="b"/>, facing these ways, take up any of the same space.</summary>
    public static bool Overlap(Vector2 a, float aFacing, (float Ahead, float Aside, float Up, float Radius)[] aSpace, Vector2 b, float bFacing, (float Ahead, float Aside, float Up, float Radius)[] bSpace) {
        Vector2 aAhead = Vector2.FromAngle(aFacing), bAhead = Vector2.FromAngle(bFacing);
        Vector2 aSide = BodySide.Out(aAhead, BodySide.Left), bSide = BodySide.Out(bAhead, BodySide.Left);
        foreach (var (ahead, aside, up, radius) in aSpace)
            foreach (var (otherAhead, otherAside, otherUp, otherRadius) in bSpace) {
                float reach = radius + otherRadius, rise = up - otherUp;
                if ((a + aAhead * ahead + aSide * aside).DistanceSquaredTo(b + bAhead * otherAhead + bSide * otherAside) + rise * rise < reach * reach) return true;
            }
        return false;
    }
}
