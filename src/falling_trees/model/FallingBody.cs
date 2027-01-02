using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// What the parts of a falling tree do to a body they come down on: the crown hurts it and the trunk crushes it.
/// The trunk of a tree too small to crush does what a crown does.
/// </summary>
internal enum TreeTouch { None, Crown, Trunk }

/// <summary>The trunk and crown of a falling tree as they come down over the ground, moved by the same motion the view draws.</summary>
internal sealed class FallingBody {
    /// <summary>The share of a tree's height its trunk reaches with weight enough to crush; above it are twigs.</summary>
    private const float TrunkShare = .85f;
    /// <summary>How much thinner the trunk is at its top than at its foot.</summary>
    private const float Taper = .7f;
    /// <summary>How close to the foot of the trunk a body is beside the tree rather than under it.</summary>
    private const float BesideStump = .35f;

    /// <summary>How tall an adult tree has to be for its trunk to crush, in metres.</summary>
    internal const float CrushingHeight = 4;

    internal readonly TreeFall Motion;
    /// <summary>Where the trunk stood, and how wide its trunk and crown reach to either side.</summary>
    internal readonly Vector2 Foot;
    internal readonly float TrunkRadius, CrownRadius;
    private readonly float crownFrom, heading, ground;
    private float swungBefore;

    internal float Length => Motion.Length;
    /// <summary>Whether it has any height to fall from: a sprout planted today has none.</summary>
    internal bool Falls => Length > 0;
    /// <summary>Whether its trunk is heavy enough to crush.</summary>
    internal readonly bool Crushes;
    /// <summary>The way it lies over the ground now.</summary>
    internal float Heading => heading + Motion.Swung;

    internal FallingBody(Thing tree, float heading, float ground, float rests = float.PositiveInfinity, float swing = 0) {
        (this.heading, this.ground) = (heading, ground);
        bool mangrove = WorldModels.IsMangrove(tree);
        var seat = WorldModels.Trunk(tree.Id, tree.TreeStage).Seat;
        Foot = tree.Pos + new Vector2(seat.X, seat.Z);
        Motion = WorldModels.Topple(tree.Id, TreePlanting.BaseScale(tree.Id) * TreePlanting.GrowthScale(tree.TreeStage), mangrove, heading, rests, swing);
        var hits = WorldModels.Hits(tree);
        Crushes = TreePlanting.IsAdult(tree) && Length >= CrushingHeight;
        (TrunkRadius, CrownRadius, crownFrom) = (hits[0].Radius, hits[^1].Radius, hits[^1].Bottom);
    }

    internal void Advance(float dt) {
        swungBefore = Motion.Swung;
        Motion.Advance(dt);
    }

    /// <summary>
    /// What has come down on a round body at <paramref name="at"/> whose top is <paramref name="top"/> high in the world:
    /// the falling wood has sunk to that height over it, or to the ground.
    /// </summary>
    internal TreeTouch Touches(Vector2 at, float radius, float top) {
        if (!Falls) return TreeTouch.None;
        var to = at - Foot;
        float way = to.Angle();
        // While it swings aside the tree sweeps the ground between one step and the next, so the body is measured from the nearest way in between.
        float from = Mathf.AngleDifference(way, heading + swungBefore), until = Mathf.AngleDifference(way, Heading);
        float off = from * until <= 0 && Math.Abs(from - until) < MathF.PI ? 0 : Math.Abs(from) < Math.Abs(until) ? from : until;
        float distance = to.Length(), along = distance * MathF.Cos(off), across = Math.Abs(distance * MathF.Sin(off));
        if (along <= BesideStump || along > Length + radius) return TreeTouch.None;
        // A body far down a slope or a cliff from the tree is below its reach.
        float above = top - ground;
        if (above < -1) return TreeTouch.None;
        if (Motion.Angle < Math.Min(MathF.Atan2(along, Math.Max(above, .05f)), Motion.Lands)) return TreeTouch.None;
        if (along <= Length * TrunkShare && across <= TrunkRadius * (1 - Taper * along / Length) + radius) return Crushes ? TreeTouch.Trunk : TreeTouch.Crown;
        return along >= crownFrom && across <= CrownRadius + radius ? TreeTouch.Crown : TreeTouch.None;
    }

    /// <summary>The way out from under the falling tree to the side a spot is on, or null when it is clear of it by <paramref name="room"/> already.</summary>
    internal Vector2? WayClear(Vector2 at, float room) {
        if (!Falls) return null;
        var along = Vector2.FromAngle(Heading);
        var to = at - Foot;
        float down = to.Dot(along), side = to.Dot(along.Orthogonal()), clear = CrownRadius + room;
        if (down <= 0 || down > Length + room || Math.Abs(side) >= clear) return null;
        return along.Orthogonal() * (side < 0 ? -1 : 1);
    }
}
