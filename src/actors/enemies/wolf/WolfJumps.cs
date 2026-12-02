using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Wolves getting over ledges in <paramref name="world"/>: up anything a person can climb, kicking off the wall once above
/// a person's pull-up, and down anything a person can drop.
/// A wolf walks round a taller or deeper ledge, and one hunting a player out of its reach on top tries once, falls back
/// and gives up.
/// </summary>
public sealed class WolfJumps(World world) {
    /// <summary>
    /// How far from a ledge a wolf springs, how far past its face it lands, far enough for its hind paws to come down
    /// clear of the lip, and the smallest change of height it jumps rather than walks.
    /// </summary>
    private const float Takeoff = .75f, Landing = .75f, WalkUnder = .32f;
    /// <summary>How much further out a wolf lands leaping down, so its hips clear the lip.</summary>
    private const float LeapOut = .25f;

    private static float LandingPast(float rise) => rise < 0 ? Landing + LeapOut : Landing;

    /// <summary>Whether a wolf can jump up or leap down a ledge it meets going <paramref name="way"/>, with room to land.</summary>
    internal static bool Fits(World world, SurfaceLip lip, Vector2 way) {
        float rise = lip.ToHeight - lip.FromHeight;
        if (Math.Abs(rise) < WalkUnder) return true;
        if (rise is > SurfaceCrossing.TallestClimb or < -SurfaceCrossing.DeepestDrop) return false;
        var to = lip.Edge + way * LandingPast(rise);
        for (int i = 1; i <= 4; i++) if (!world.CanStand(lip.Edge.Lerp(to, i / 4f))) return false;
        return !SurfaceLip.HasSharpChange(world, lip.Edge + way * .004f, to);
    }

    /// <summary>Whether a wolf may walk from one spot to the next without coming up against a ledge it cannot get over.</summary>
    internal bool WayOpen(Vector2 from, Vector2 to) {
        var delta = to - from;
        if (delta == Vector2.Zero) return true;
        float distance = delta.Length();
        return SurfaceCrossing.RouteOpen(world, from, from + delta * ((distance + Takeoff) / distance), LedgeRule.Wolf);
    }

    /// <summary>Whether two spots a lunge apart have no ledge between them that a wolf would have to jump.</summary>
    internal bool SameLevel(Vector2 from, Vector2 to) {
        world.WalkingHeight(from, out bool near);
        var delta = to - from;
        if (!near || delta == Vector2.Zero) return true;
        return !SurfaceLip.TryFind(world, from, delta.Normalized(), 0, delta.Length(), out var lip) ||
            Math.Abs(lip.ToHeight - lip.FromHeight) < WalkUnder;
    }

    /// <summary>Moves every jumping wolf on through its jump and notes where each wolf starts the tick.</summary>
    internal void Begin(float dt) {
        foreach (var wolf in world.S.Wolves) {
            if (wolf.Jump is WolfJump jump) Advance(wolf, jump, dt);
            wolf.TickFrom = wolf.Pos;
        }
    }

    /// <summary>
    /// After the wolves have moved: holds a jumping wolf on its jump, and turns a move that reached a ledge into a jump, or
    /// stops it short of a ledge it cannot get over.
    /// </summary>
    internal void Finish() {
        foreach (var wolf in world.S.Wolves) {
            if (wolf.TickFrom is not Vector2 from) continue;
            if (wolf.Jump != null) wolf.Pos = from;
            else Settle(wolf, from);
        }
    }

    private void Advance(Wolf wolf, WolfJump jump, float dt) {
        jump.Time = Math.Min(jump.Time + dt, jump.Timing.Seconds);
        wolf.Pos = jump.At(jump.Progress);
        if (!jump.Done) return;
        wolf.Pos = jump.Landing; wolf.Jump = null; wolf.Route.Clear();
        if (jump.Kind == WolfJumpKind.FallsShort) GiveUp(wolf, jump);
    }

    private void Settle(Wolf wolf, Vector2 from) {
        var moved = wolf.Pos - from;
        if (moved == Vector2.Zero || !OnItsFeet(wolf)) return;
        world.WalkingHeight(from, out bool near);
        if (!near) return;
        float distance = moved.Length();
        var way = moved / distance;
        if (!SurfaceLip.TryFind(world, from, way, 0, distance + Takeoff, out var lip)) return;
        float rise = lip.ToHeight - lip.FromHeight;
        if (Math.Abs(rise) < WalkUnder) return;
        wolf.Pos = from;
        wolf.Route.Clear();
        var to = lip.Edge + way * LandingPast(rise);
        if (Fits(world, lip, way)) {
            var kind = rise > SurfaceCrossing.MuscleUpFrom ? WolfJumpKind.WallUp : rise > 0 ? WolfJumpKind.Up : WolfJumpKind.Down;
            wolf.Jump = new WolfJump {
                Kind = kind,
                From = from,
                Edge = lip.Edge,
                To = to,
                FromHeight = world.WalkingHeight(from),
                ToHeight = world.WalkingHeight(to)
            };
        } else if (rise > 0 && world.PlayerById(wolf.Target) is PlayerState prey && (prey.Pos - lip.Edge).Dot(way) > 0) {
            wolf.Jump = new WolfJump {
                Kind = WolfJumpKind.FallsShort,
                From = from,
                Edge = lip.Edge,
                To = to,
                FromHeight = world.WalkingHeight(from),
                ToHeight = lip.ToHeight
            };
        } else if (wolf.Target == 0) wolf.Heading = (-way).Angle();
    }

    /// <summary>Whether the wolf is moving about on its own feet, rather than leaping, holding or reeling.</summary>
    private static bool OnItsFeet(Wolf wolf) => !WolfSnap.Active(wolf) && wolf.Leap <= 0 && !wolf.Pinning && !wolf.Feeding &&
        !wolf.Tugging && wolf.Side == 0 && !WolfCounter.Active(wolf) && wolf.Stagger <= 0;

    /// <summary>A wolf that fell short of its player goes back to patrolling away from them and leaves them alone for a while.</summary>
    private void GiveUp(Wolf wolf, WolfJump jump) {
        int target = wolf.Target;
        WolfPatrols.Patrol(wolf, (-jump.Forward).Angle());
        if (target != 0 && !wolf.Shunned.Contains(target)) wolf.Shunned.Add(target);
    }

    /// <summary>
    /// Runs a hunting wolf that found no way to its player straight at them, so a ledge too tall for it ends the hunt with
    /// one try.
    /// </summary>
    internal void Approach(Wolf wolf, Vector2 at, float step) {
        var delta = at - wolf.Pos;
        if (delta.LengthSquared() > step * step) delta = delta.Normalized() * step;
        wolf.Pos = world.Slide(wolf.Pos, delta);
    }
}
