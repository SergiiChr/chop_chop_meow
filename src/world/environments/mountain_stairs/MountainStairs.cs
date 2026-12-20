using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Places and builds successive segments in the valley ranges, and supplies their finished walking surface.</summary>
public sealed class MountainStairs(World world) : IWalkingSurface {
    internal const float CarvingWork = 12, WorkReach = 1.35f;
    private const float SnapReach = 1.65f, PlaceReach = 3f;

    internal Vector2 Snap(Vector2 at) {
        float distance = SnapReach * SnapReach;
        var snapped = at;
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            if (site.MountainStairStage != MountainStairStage.Built) continue;
            var landing = MountainStairSegment.Of(site).Landing;
            float next = at.DistanceSquaredTo(landing);
            if (next < distance) { distance = next; snapped = landing; }
        }
        return snapped;
    }

    /// <summary>Checks the surface the player is on and the full stretch of hillside the segment will occupy.</summary>
    internal string? PlacementBlock(Vector2 at, float rotation) {
        if (!at.IsFinite() || !MountainStairSegment.ValidRotation(rotation)) return "Start on dry, open ground or the upper tread.";
        if (!AtBase(at, PlaceReach)) return "Walk to the foot of the stairs or onto the upper tread.";
        var previous = SegmentEndingAt(at);
        if (!World.Open(at) && previous == null) return "Start on dry, open ground or the upper tread.";
        int bend = BendFrom(previous, rotation);
        if (Math.Abs(bend) > MountainStairSegment.MaxBend) return "Turn the next stair segment no more than 45 degrees.";
        var segment = new MountainStairSegment(at, rotation, previous?.LandingHeight ?? world.WalkingHeight(at), bend);
        var tip = segment.Landing;
        if (BadlandsTerrain.Contains(at) || !Terrain.OnMap(Terrain.TileAt(tip)) || Terrain.Sea(tip) || Terrain.InLake(tip)) return "Start on dry, open ground or the upper tread.";
        if (MountainShape.Surface(tip) < segment.BaseHeight + .65f || Terrain.FromMountains(tip) > 0) return "Aim uphill along the rock face.";

        for (int i = 0; i <= MountainStairSegment.Treads; i++) {
            const float halfWidth = MountainStairSegment.HalfWidth;
            float along = i * MountainStairSegment.TreadDepth;
            var center = segment.At(along);
            float tread = segment.BaseHeight + i * MountainStairSegment.TreadRise;
            float rock = MountainShape.Surface(center);
            float left = MountainShape.Surface(segment.At(along, -halfWidth));
            float right = MountainShape.Surface(segment.At(along, halfWidth));
            if (rock - tread > 1.35f || tread - rock > 1.65f || Math.Max(left, right) - tread > 3.15f || tread - Math.Min(left, right) > 2.8f)
                return "Follow the slope where the stair treads can stay close to the rock.";
            if (Terrain.FromMountains(center) < 5 && (World.InOutcrop(center, 2.5f) || TunnelTerrain.InApproach(center) || ValleyCaves.MouthWay(center) > 0))
                return "Keep the mountain stairs clear of caves, mines and dens.";
        }

        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            var other = MountainStairSegment.Of(site);
            if (at.DistanceSquaredTo(other.Base) < .01f) return "Leave room around the existing mountain stairs.";
            if (at.DistanceSquaredTo(other.Base) > 4 * MountainStairSegment.CutReach * MountainStairSegment.CutReach) continue;
            for (float along = .15f; along < MountainStairSegment.Length; along += .3f)
                for (float across = -.9f; across <= .91f; across += .3f)
                    if (other.EdgeDistance(segment.At(along, across)) < -.04f)
                        return "Leave room around the existing mountain stairs.";
        }
        foreach (var t in world.Things) {
            if (t.Kind == ThingKind.MountainStairs || !t.TakesGround || t.CaveFloor != null || t.IsResource && t.Remaining <= 0 && t.Kind != ThingKind.Tree) continue;
            float radius = World.Footprint(t.Kind) * (Construction.IsZone(t.Kind) ? Mathf.Sqrt2 : 1);
            if (segment.EdgeDistance(t.Pos) < radius + .3f) return "Leave room around resources and buildings.";
        }
        return null;
    }

    internal void SetStart(Thing site) {
        var previous = SegmentEndingAt(site.Pos);
        site.MountainStairBaseHeight = previous?.LandingHeight ?? world.WalkingHeight(site.Pos);
        site.MountainStairBend = BendFrom(previous, site.Rotation);
    }

    private MountainStairSegment? SegmentEndingAt(Vector2 at) {
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            if (site.MountainStairStage != MountainStairStage.Built) continue;
            var segment = MountainStairSegment.Of(site);
            if (at == segment.Landing) return segment;
        }
        return null;
    }

    private static int BendFrom(MountainStairSegment? previous, float rotation) =>
        previous is MountainStairSegment segment ? Mathf.RoundToInt(Mathf.AngleDifference(rotation, segment.Rotation) / MountainStairSegment.Turn) : 0;

    private bool AtBase(Vector2 at, float reach) {
        var from = world.Player;
        float distance = from.DistanceTo(at);
        if (distance > reach || !world.CanStandDry(at) || !world.CanStandDry(from)) return false;
        float height = world.WalkingHeight(at);
        if (MathF.Abs(world.WalkingHeight(from) - height) > .38f) return false;
        int samples = Mathf.CeilToInt(distance / .22f);
        for (int i = 1; i < samples; i++) {
            var p = from.Lerp(at, (float)i / samples);
            if (!world.CanStandDry(p) || MathF.Abs(world.WalkingHeight(p) - height) > .38f) return false;
        }
        return true;
    }

    internal bool Reserved(Vector2 at, float radius) {
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs))
            if (MountainStairSegment.Of(site).EdgeDistance(at) < radius) return true;
        return false;
    }

    internal bool AtWork(Thing site) => world.Near(site, WorkReach) && AtBase(site.Pos, WorkReach);

    internal string? CarveBlock(Thing site) {
        if (site.MountainStairStage != MountainStairStage.Marked) return "The rock is already trimmed.";
        if (world.BestTool(Mines.DiggingTool) == null) return "Carry a pickaxe to trim the rock for the mountain stairs.";
        if (!AtWork(site)) return "Walk to the foot of this segment.";
        return null;
    }

    internal void Carve(Thing site, float dt) {
        site.Progress = Math.Min(CarvingWork, site.Progress + dt * world.Speed(world.BestTool(Mines.DiggingTool)));
        if (site.Progress < CarvingWork) return;
        site.MountainStairStage = MountainStairStage.Carved;
        world.Say("Rock trimmed. Select the site to build the steps.");
    }

    /// <summary>Fits the steps and opens this segment to everyone. Stone from the cut supplies the steps.</summary>
    public bool BuildSteps(Thing site) {
        if (site.Kind != ThingKind.MountainStairs || site.MountainStairStage != MountainStairStage.Carved || world.Find(site.Id) != site) return false;
        if (!AtWork(site)) { world.Say("Walk to the foot of this segment."); return false; }
        if (world.Busy() || world.Forwarded(Verb.BuildMountainStairs, site.Id)) return false;
        site.MountainStairStage = MountainStairStage.Built;
        world.Play("place_building", site.Pos);
        world.Say("Steps built. Continue from the upper tread.");
        return true;
    }

    internal static bool Valid(Thing t) => t.Kind != ThingKind.MountainStairs ||
        t.CaveFloor == null && t.Pos.IsFinite() && Terrain.OnMap(Terrain.TileAt(t.Pos)) && MountainStairSegment.ValidRotation(t.Rotation)
        && float.IsFinite(t.MountainStairBaseHeight) && t.MountainStairBaseHeight >= 0 && t.MountainStairBaseHeight <= 90
        && t.MountainStairBend is >= -MountainStairSegment.MaxBend and <= MountainStairSegment.MaxBend
        && Enum.IsDefined(t.MountainStairStage) && t.Progress >= 0 && t.Progress <= CarvingWork
        && (t.MountainStairStage == MountainStairStage.Marked ? t.Progress < CarvingWork : t.Progress == CarvingWork);

    float? IWalkingSurface.HeightAt(Vector2 at, out bool nearby) => FloorAt(at, out nearby);

    internal float? FloorAt(Vector2 at, out bool nearby) {
        float? top = null;
        nearby = false;
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            if (site.MountainStairStage != MountainStairStage.Built || site.Pos.DistanceSquaredTo(at) > 120) continue;
            var segment = MountainStairSegment.Of(site);
            float edge = segment.EdgeDistance(at);
            nearby |= edge <= SurfaceCrossing.ApproachReach + 1;
            if (edge > .001f) continue;
            float height = segment.TreadHeight(at);
            if (top == null || height > top.Value) top = height;
        }
        return top;
    }
}
