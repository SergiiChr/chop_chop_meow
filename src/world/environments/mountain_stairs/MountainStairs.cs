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
        if (!at.IsFinite() || !MountainStairSegment.ValidRotation(rotation)) return "Start on dry, open ground or the last landing.";
        if (!AtBase(at, PlaceReach)) return "Walk to the foot of the stairs or onto the landing.";
        var segment = new MountainStairSegment(at, rotation, world.WalkingHeight(at));
        if (!World.Open(at) && !OnLanding(at)) return "Start on dry, open ground or the last landing.";
        var tip = segment.Landing;
        if (BadlandsTerrain.Contains(at) || !Terrain.OnMap(Terrain.TileAt(tip)) || Terrain.Sea(tip) || Terrain.InLake(tip)) return "Start on dry, open ground or the last landing.";
        if (MountainShape.Surface(tip) < segment.BaseHeight + .65f || Terrain.FromMountains(tip) > 0) return "Aim the mountain stairs uphill into the rock.";

        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            var other = MountainStairSegment.Of(site);
            if (at.DistanceSquaredTo(other.Base) < .01f) return "Leave room around the existing mountain stairs.";
            if (at.DistanceSquaredTo(other.Base) > 4 * MountainStairSegment.CutReach * MountainStairSegment.CutReach) continue;
            bool joins = site.MountainStairStage == MountainStairStage.Built && at.DistanceSquaredTo(other.Landing) < .01f;
            var side = segment.Up.Orthogonal();
            for (float along = .25f; along <= at.DistanceTo(tip) + MountainStairSegment.LandingRadius; along += .5f)
                for (float across = -1.5f; across <= 1.5f; across += .5f) {
                    var p = at + segment.Up * along + side * across;
                    if (segment.EdgeDistance(p, out float incoming) > 0 || other.EdgeDistance(p, out float previous) > 0) continue;
                    if (!joins || MathF.Abs(segment.TreadHeight(incoming) - other.TreadHeight(previous)) > .01f)
                        return "Leave room around the existing mountain stairs.";
                }
        }
        foreach (var t in world.Things) {
            if (t.Kind == ThingKind.MountainStairs || !t.TakesGround || t.CaveFloor != null || t.IsResource && t.Remaining <= 0 && t.Kind != ThingKind.Tree) continue;
            float radius = World.Footprint(t.Kind) * (Construction.IsZone(t.Kind) ? Mathf.Sqrt2 : 1);
            if (segment.EdgeDistance(t.Pos, out _) < radius + .3f) return "Leave room around resources and buildings.";
        }
        for (float along = 0; along <= at.DistanceTo(tip) + MountainStairSegment.LandingRadius; along += .65f) {
            var p = at + segment.Up * along;
            if (Terrain.FromMountains(p) < 5 && (World.InOutcrop(p, 2.5f) || TunnelTerrain.InApproach(p) || ValleyCaves.MouthWay(p) > 0))
                return "Keep the mountain stairs clear of caves, mines and dens.";
        }
        return null;
    }

    private bool OnLanding(Vector2 at) {
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs))
            if (site.MountainStairStage == MountainStairStage.Built && at == MountainStairSegment.Of(site).Landing) return true;
        return false;
    }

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
            if (MountainStairSegment.Of(site).EdgeDistance(at, out _) < radius) return true;
        return false;
    }

    internal bool AtWork(Thing site) => world.Near(site, WorkReach) && AtBase(site.Pos, WorkReach);

    internal string? CarveBlock(Thing site) {
        if (site.MountainStairStage != MountainStairStage.Marked) return "The rock is already carved.";
        if (world.BestTool(Mines.DiggingTool) == null) return "Carry a pickaxe to carve the mountain stairs.";
        if (!AtWork(site)) return "Walk to the foot of this segment.";
        return null;
    }

    internal void Carve(Thing site, float dt) {
        site.Progress = Math.Min(CarvingWork, site.Progress + dt * world.Speed(world.BestTool(Mines.DiggingTool)));
        if (site.Progress < CarvingWork) return;
        site.MountainStairStage = MountainStairStage.Carved;
        world.Say("Rock carved. Select the site to build the steps.");
    }

    /// <summary>Fits the steps and opens this segment to everyone. Stone from the cut supplies the steps.</summary>
    public bool BuildSteps(Thing site) {
        if (site.Kind != ThingKind.MountainStairs || site.MountainStairStage != MountainStairStage.Carved || world.Find(site.Id) != site) return false;
        if (!AtWork(site)) { world.Say("Walk to the foot of this segment."); return false; }
        if (world.Busy() || world.Forwarded(Verb.BuildMountainStairs, site.Id)) return false;
        site.MountainStairStage = MountainStairStage.Built;
        world.Play("place_building", site.Pos);
        world.Say("Steps built. Continue from the next landing.");
        return true;
    }

    internal static bool Valid(Thing t) => t.Kind != ThingKind.MountainStairs ||
        t.CaveFloor == null && t.Pos.IsFinite() && Terrain.OnMap(Terrain.TileAt(t.Pos)) && MountainStairSegment.ValidRotation(t.Rotation)
        && float.IsFinite(t.MountainStairBaseHeight) && t.MountainStairBaseHeight >= 0 && t.MountainStairBaseHeight <= 90
        && Enum.IsDefined(t.MountainStairStage) && t.Progress >= 0 && t.Progress <= CarvingWork
        && (t.MountainStairStage == MountainStairStage.Marked ? t.Progress < CarvingWork : t.Progress == CarvingWork);

    float? IWalkingSurface.HeightAt(Vector2 at, out bool nearby) => FloorAt(at, out nearby);

    internal float? FloorAt(Vector2 at, out bool nearby) {
        float? top = null;
        nearby = false;
        foreach (var site in world.ThingsOf(ThingKind.MountainStairs)) {
            if (site.MountainStairStage != MountainStairStage.Built || site.Pos.DistanceSquaredTo(at) > 120) continue;
            var segment = MountainStairSegment.Of(site);
            float edge = segment.EdgeDistance(at, out float along);
            nearby |= edge <= SurfaceCrossing.ApproachReach + 1;
            if (edge > 0) continue;
            float height = segment.TreadHeight(along);
            if (top == null || height > top.Value) top = height;
        }
        return top;
    }
}
