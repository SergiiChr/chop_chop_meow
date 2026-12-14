using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Fits the tracks, the hands and the full load through each straight leg and turn.</summary>
internal sealed class AutomatonCarryRoute {
    internal const float GripOffset = 1.12f, GripSpacing = .48f, GripHeight = .88f, GripDepth = .36f;
    private const float Step = .16f, MaxTrackHeightChange = .23f;
    private static readonly Vector2 Body = new(Automatons.Width, Automatons.Length);
    private const float GripReach = GripOffset + GripDepth * .5f;
    private static readonly Vector2 Arms = new(GripSpacing * 2 + .20f, GripReach - Automatons.Length * .5f);
    private readonly World world;
    private readonly Thing actor;
    private readonly CarryClearance clearance;
    private readonly Vector2 cargo;
    private readonly float sweep;

    internal AutomatonCarryRoute(World world, Thing actor, HeavyLoad load) {
        this.world = world;
        this.actor = actor;
        clearance = new(world, load);
        cargo = new(load.Length, load.Width);
        sweep = new Vector2(load.HalfLength, Math.Max(GripReach, GripOffset + load.Width * .5f)).Length();
    }

    internal static CarryPose Held(CarryPose actorPose, bool flipped) =>
        new(actorPose.At + Vector2.Down.Rotated(actorPose.Angle) * GripOffset, actorPose.Angle + (flipped ? Mathf.Pi : 0));

    internal readonly record struct Leg(CarryPose Target, bool Loaded = false);

    internal Leg[]? Plan(Thing thing, Vector2 destination, out bool flipped) {
        var from = new CarryPose(actor.Pos, actor.Rotation);
        var side = Vector2.Down.Rotated(thing.Rotation) * GripOffset;
        var first = new CarryPose(thing.Pos - side, thing.Rotation);
        var second = new CarryPose(thing.Pos + side, thing.Rotation + Mathf.Pi);
        flipped = from.At.DistanceSquaredTo(first.At) > from.At.DistanceSquaredTo(second.At);
        var path = PlanLegs(from, flipped ? second : first, destination);
        if (path != null) return path;
        flipped = !flipped;
        return PlanLegs(from, flipped ? second : first, destination);
    }

    private Leg[]? PlanLegs(CarryPose from, CarryPose pickup, Vector2 destination) {
        if (!Automatons.InOrderRange(from.At, pickup.At)) return null;
        float approach = from.At.IsEqualApprox(pickup.At) ? from.Angle : Vector2.Down.AngleTo(pickup.At - from.At);
        var facePickup = new CarryPose(from.At, approach);
        var driveToPickup = pickup with { Angle = approach };
        if (!Between(from, facePickup, false) || !Between(facePickup, driveToPickup, false)
            || !Between(driveToPickup, pickup, false) || !Fits(pickup, true)) return null;

        var toDestination = destination - pickup.At;
        float forward = toDestination.IsZeroApprox() ? pickup.Angle : Vector2.Down.AngleTo(toDestination);
        float reverse = forward + Mathf.Pi;
        if (Mathf.Abs(Mathf.AngleDifference(pickup.Angle, reverse)) < Mathf.Abs(Mathf.AngleDifference(pickup.Angle, forward)))
            (forward, reverse) = (reverse, forward);
        foreach (float angle in (ReadOnlySpan<float>)[forward, reverse]) {
            var turn = pickup with { Angle = angle };
            var drop = new CarryPose(destination - Vector2.Down.Rotated(angle) * GripOffset, angle);
            if (Between(pickup, turn, true) && Between(turn, drop, true))
                return [new(facePickup), new(driveToPickup), new(pickup), new(turn, Loaded: true), new(drop, Loaded: true)];
        }
        return null;
    }

    internal bool Between(CarryPose from, CarryPose to, bool carrying) {
        if (from.At != to.At && !world.Automatons.ClearLeg(actor, from.At, to.At)) return false;
        float turn = Mathf.Abs(Mathf.AngleDifference(from.Angle, to.Angle));
        float reach = carrying ? sweep : Automatons.Clearance;
        int steps = Math.Max(1, Mathf.CeilToInt((from.At.DistanceTo(to.At) + turn * reach) / Step));
        for (int i = 0; i <= steps; i++)
            if (!Fits(HeavyCarryRoute.Between(from, to, i / (float)steps), carrying)) return false;
        return true;
    }

    private bool Fits(CarryPose pose, bool carrying) {
        if (!clearance.FitsRectangle(pose, Body, actor)) return false;
        float height = world.WalkingHeight(pose.At);
        for (int side = -1; side <= 1; side += 2) {
            for (int end = -1; end <= 1; end += 2) {
                var foot = pose.At + new Vector2(side * Automatons.Width * .5f, end * Automatons.Length * .5f).Rotated(pose.Angle);
                if (Mathf.Abs(world.WalkingHeight(foot) - height) > MaxTrackHeightChange) return false;
            }
        }
        if (!carrying) return true;
        var arms = pose with { At = pose.At + Vector2.Down.Rotated(pose.Angle) * (GripReach - Arms.Y * .5f) };
        return clearance.FitsRectangle(arms, Arms, actor) && clearance.FitsRectangle(Held(pose, false), cargo, actor);
    }
}
