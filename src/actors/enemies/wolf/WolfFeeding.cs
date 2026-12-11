using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where wolves in <paramref name="world"/> stand to feed on a body lying on its back: side-on to it at the part nearest
/// them, on their own side of it where there is room, clear of each other and of the arms by the throat.
/// The game walks each feeding wolf there and the view draws it there (<see cref="FeedingSpots"/>).
/// </summary>
public sealed class WolfFeeding(World world) {
    /// <summary>How many spots along a lying body, feet to throat, a feeding wolf chooses among.</summary>
    public const int Spots = 20;
    /// <summary>
    /// How far out from the middle of a body lying on its back, and how high, the side of its trunk and of its legs are,
    /// where a feeding wolf's jaws close; and the share of the way from the feet to the throat where the legs end.
    /// </summary>
    public const float TrunkSide = .17f, TrunkTop = .2f, LegSide = .15f, LegTop = .1f, LegsEnd = .45f;
    /// <summary>How far ahead of its middle a feeding wolf's jaws are as it tears, in metres (<see cref="WolfModel.FeedingBite"/>).</summary>
    public const float BiteAhead = .588f;
    /// <summary>
    /// How far apart along a body two wolves feeding on the same side of it stand at least, the share of the way from the
    /// feet to the throat from which the arms and the pinning wolf leave no room, and how many metres further off a spot
    /// on the far side of the body counts than one on the wolf's own side.
    /// </summary>
    internal const float Apart = .5f, ArmsFrom = .8f, AcrossTheBody = 1;

    /// <summary>
    /// Where a body that went over backward at <paramref name="at"/>, having faced <paramref name="toward"/>, has its feet,
    /// and the way from there to its throat, once it lies (<see cref="Knockdown"/>).
    /// </summary>
    public static (Vector2 Feet, Vector2 Length) Lying(Vector2 at, Vector2 toward) {
        var feet = at + toward * Knockdown.KnockDownSlide;
        var throat = Knockdown.Throat(Vector3.Zero, toward, float.PositiveInfinity);
        return (feet, at + new Vector2(throat.X, throat.Z) - feet);
    }

    /// <summary>
    /// Where a feeding wolf stands, the way it faces as an angle on the ground, and how high its jaws close, to bite a lying
    /// <paramref name="body"/> at <paramref name="along"/> of the way from its feet to its throat from its <see cref="BodySide"/>
    /// <paramref name="side"/>, standing perpendicular to the body.
    /// </summary>
    public static (Vector2 At, float Facing, float JawsUp) Beside((Vector2 Feet, Vector2 Length) body, float along, int side) {
        var near = body.Feet + body.Length * along;
        // A player on their back fell from facing the way their feet now point.
        var outward = BodySide.Out(-body.Length, side);
        // The legs are lower and narrower than the trunk.
        bool legs = along < LegsEnd;
        var ahead = -outward;
        return (near + outward * (legs ? LegSide : TrunkSide) - ahead * BiteAhead, ahead.Angle(), legs ? LegTop : TrunkTop);
    }

    /// <summary>The lying body a wolf feeds on, or null: the player it pinned or the pack downed, or the body it came to eat.</summary>
    internal (Vector2 Feet, Vector2 Length)? BodyOf(Wolf wolf) {
        if (world.PlayerById(wolf.Target) is { Mauled: true, RespawnIn: <= 0 } prey)
            return Lying(prey.Pos, prey.DownedToward != Vector2.Zero ? prey.DownedToward : Vector2.Down);
        if (world.Find(wolf.Meal) is { HumanCorpse: HumanCorpse corpse } body) {
            // A body drawn only once its player respawns lies where they lay; one drawn at once falls clear of the box.
            var landing = corpse.VisibleAfter > 0 ? Vector3.Zero : world.CombatCorpses.Landing(body, corpse.FallYaw);
            return Lying(body.Pos + new Vector2(landing.X, landing.Z), -Vector2.FromAngle(corpse.FallYaw));
        }
        return null;
    }

    /// <summary>
    /// Walks a wolf <paramref name="step"/> metres toward its feeding spot at a lying <paramref name="body"/>, keeping the
    /// spot it has while it stays clear of the other wolves feeding there, and faces it in once there; returns whether it is.
    /// </summary>
    internal bool Seat(Wolf wolf, (Vector2 Feet, Vector2 Length) body, float step) {
        if (wolf.FeedSide == 0 || !Free(wolf, body, wolf.FeedAlong, wolf.FeedSide)) (wolf.FeedAlong, wolf.FeedSide) = Nearest(wolf, body);
        var (at, facing, _) = Beside(body, wolf.FeedAlong / (float)Spots, wolf.FeedSide);
        wolf.Pos = wolf.Pos.MoveToward(at, step);
        if (wolf.Pos != at) return false;
        wolf.Heading = facing;
        return true;
    }

    /// <summary>The free spot nearest the wolf, on its own side of the body unless that is full; with none free, the nearest.</summary>
    private (int Along, int Side) Nearest(Wolf wolf, (Vector2 Feet, Vector2 Length) body) {
        int near = BodySide.Of(body.Feet, -body.Length, wolf.Pos);
        if (near == 0) near = BodySide.Left;
        (int, int) best = (0, near), fallback = (0, near);
        float closest = float.PositiveInfinity, nearestAny = float.PositiveInfinity;
        for (int i = 0; i <= Spots; i++)
            foreach (int side in (ReadOnlySpan<int>)[near, -near]) {
                float away = Beside(body, i / (float)Spots, side).At.DistanceTo(wolf.Pos) + (side == near ? 0 : AcrossTheBody);
                if (away < nearestAny) { nearestAny = away; fallback = (i, side); }
                if (away < closest && Free(wolf, body, i, side)) { closest = away; best = (i, side); }
            }
        return float.IsFinite(closest) ? best : fallback;
    }

    /// <summary>Whether a wolf feeding at a spot would stand clear of the arms and of every other wolf feeding at the same body.</summary>
    private bool Free(Wolf wolf, (Vector2 Feet, Vector2 Length) body, int along, int side) {
        if (along / (float)Spots >= ArmsFrom) return false;
        float length = body.Length.Length();
        foreach (var other in world.S.Wolves)
            if (other != wolf && other.FeedSide == side && !other.Pinning && SameBody(other, wolf) && Math.Abs(other.FeedAlong - along) * length / Spots < Apart) return false;
        return true;
    }

    private static bool SameBody(Wolf a, Wolf b) => a.Meal != 0 ? a.Meal == b.Meal : a.Target == b.Target && b.Meal == 0;
}
