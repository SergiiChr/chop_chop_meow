using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Places and builds successive segments in the valley ranges, and supplies their finished walking surface.</summary>
public sealed class MountainStairs(World world) : IWalkingSurface {
    internal const float CarvingWork = 12, FittingWork = 12, WorkReach = 1.35f;
    private const float WorkerReach = .24f;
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
        if (!AtBase(at, world.Player, PlaceReach)) return "Walk to the foot of the stairs or onto the upper tread.";
        var segment = PlanAt(at, rotation, out bool connects);
        if (!World.Open(at) && !connects) return "Start on dry, open ground or the upper tread.";
        if (Math.Abs(segment.Bend) > MountainStairSegment.MaxBend) return "Turn the next stair segment no more than 45 degrees.";
        var tip = segment.Landing;
        if (BadlandsTerrain.Contains(at) || !Terrain.OnMap(Terrain.TileAt(tip)) || Terrain.Sea(tip) || Terrain.InLake(tip)) return "Start on dry, open ground or the upper tread.";
        if (MountainShape.Surface(tip) < segment.BaseHeight + .65f || Terrain.FromMountains(tip) > 0) return "Aim uphill along the rock face.";

        bool summit = connects && VolcanoCrater.OnFace(tip);
        float depth = summit ? 4 : 1.35f;
        float bank = summit ? 5 : 3.15f;
        for (int i = 0; i <= MountainStairSegment.Treads; i++) {
            const float halfWidth = MountainStairSegment.HalfWidth;
            float along = i * MountainStairSegment.TreadDepth;
            var center = segment.At(along);
            float tread = segment.BaseHeight + i * MountainStairSegment.TreadRise;
            float rock = MountainShape.Surface(center);
            float left = MountainShape.Surface(segment.At(along, -halfWidth));
            float right = MountainShape.Surface(segment.At(along, halfWidth));
            if (rock - tread > depth || tread - rock > 1.65f || Math.Max(left, right) - tread > bank || tread - Math.Min(left, right) > 2.8f)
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
            if (t.Kind == ThingKind.Workshop) {
                if (WorkshopSite.OverlapsStairs(t.Pos, t.Rotation, segment)) return "Leave the Workshop and its exit clear.";
                continue;
            }
            float radius = World.Footprint(t.Kind) * (Construction.IsZone(t.Kind) || t.Kind == ThingKind.Tent ? Mathf.Sqrt2 : 1);
            if (segment.EdgeDistance(t.Pos) < radius + .3f) return "Leave room around resources and buildings.";
            if (t.Kind == ThingKind.BeehiveCokeOven && segment.EdgeDistance(CokeOvenWindow.At(t)) < CaveMap.BodyRadius)
                return "Leave the oven’s bottom window clear.";
            if (t.Kind == ThingKind.BeehiveCokeOven && segment.EdgeDistance(BeehiveCokeOven.Stand(t)) < CaveMap.BodyRadius)
                return "Leave the oven's loading steps clear.";
        }
        return null;
    }

    internal void SetStart(Thing site) {
        var segment = PlanAt(site.Pos, site.Rotation);
        site.MountainStairBaseHeight = segment.BaseHeight;
        site.MountainStairBend = segment.Bend;
    }

    /// <summary>The shape a plan will build from this already snapped point.</summary>
    internal MountainStairSegment PlanAt(Vector2 at, float rotation) => PlanAt(at, rotation, out _);

    private MountainStairSegment PlanAt(Vector2 at, float rotation, out bool connects) {
        var previous = SegmentEndingAt(at);
        connects = previous.HasValue;
        return new MountainStairSegment(at, rotation, previous?.LandingHeight ?? world.WalkingHeight(at), BendFrom(previous, rotation));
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

    private bool AtBase(Vector2 at, Vector2 from, float reach) {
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

    internal bool AtWork(Thing site, Vector2 from) => AtBase(site.Pos, from, WorkReach);

    /// <summary>On a joined segment, stand on the previous upper tread just behind the seam.</summary>
    private Vector2 WorkSpot(Thing site) => SegmentEndingAt(site.Pos) is MountainStairSegment previous
        ? previous.Landing - previous.Up * .32f : site.Pos;

    internal bool WalkToWork(Worker worker, Thing site, float dt) {
        if (!world.Walk(worker, WorkSpot(site), dt, WorkerReach, exact: true)) return false;
        if (AtWork(site, worker.Pos)) return true;
        worker.Status = World.BlockedPath;
        return false;
    }

    private static string? WorkTool(MountainStairStage stage) => stage switch {
        MountainStairStage.Marked => Mines.DiggingTool,
        MountainStairStage.Supplied => Mines.FittingTool,
        _ => null
    };

    internal string? BuildBlock(Thing site) {
        if (!AtWork(site, world.Player)) return "Walk to the foot of this segment.";
        return site.MountainStairStage switch {
            MountainStairStage.Marked when world.BestTool(Mines.DiggingTool) == null => "Carry a pickaxe to trim the rock for the mountain stairs.",
            MountainStairStage.Supplied when world.BestTool(Mines.FittingTool) == null => "Carry a hammer to fit the steps.",
            MountainStairStage.Carved => "Deliver the stair materials first.",
            MountainStairStage.Built => "The steps are already built.",
            _ => null
        };
    }

    public int Need(Thing site, string item) => site.Kind == ThingKind.MountainStairs && site.MountainStairStage == MountainStairStage.Carved
        && world.Data.MountainStairMaterials.TryGetValue(item, out int amount) ? Math.Max(0, amount - site.Inventory[item]) : 0;

    public int Supply(Thing site, string item, int count) {
        int need = Need(site, item);
        if (need == 0 || count <= 0 || world.Find(site.Id) != site) return 0;
        if (!AtWork(site, world.Player)) { world.Say("Walk to the foot of this segment."); return 0; }
        if (world.Busy() || world.Forwarded(Verb.SupplyMountainStairs, site.Id, item: item, count: count)) return 0;
        return world.S.Backpack.TransferTo(site.Inventory, item, Math.Min(count, need));
    }

    internal void Tick(Thing site) {
        if (site.MountainStairStage != MountainStairStage.Carved || !site.Inventory.Spend(world.Data.MountainStairMaterials)) return;
        site.MountainStairStage = MountainStairStage.Supplied;
        site.Progress = 0;
        world.Say("Materials delivered. Fit the steps with a hammer or assign a builder.");
    }

    internal void Work(Thing site, float dt) {
        if (WorkTool(site.MountainStairStage) is string need && world.BestTool(need) is string tool) Work(site, dt, tool);
    }

    internal bool Build(Worker worker, Thing site, float dt) {
        if (WorkTool(site.MountainStairStage) is not string need) {
            worker.Status = site.MountainStairStage == MountainStairStage.Carved ? "Waiting for stair materials" : "Steps built";
            return false;
        }
        switch (world.Equip(worker, need, site, dt)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: return false;
        }
        bool trimming = site.MountainStairStage == MountainStairStage.Marked;
        worker.Status = trimming ? "Trimming rock for the steps" : "Fitting the steps";
        if (WalkToWork(worker, site, dt)) {
            worker.WorkState = trimming ? WorkerWorkState.Digging : WorkerWorkState.Hammering;
            Work(site, dt, worker.Tool);
        }
        return true;
    }

    /// <summary>Both players and builders add their tool work to the same stage.</summary>
    private void Work(Thing site, float dt, string tool) {
        bool trimming = site.MountainStairStage == MountainStairStage.Marked;
        site.Progress += dt * world.Speed(tool);
        if (site.Progress < (trimming ? CarvingWork : FittingWork)) return;
        site.Progress = trimming ? CarvingWork : FittingWork;
        site.Rounds++;
        if (trimming) {
            site.MountainStairStage = MountainStairStage.Carved;
            world.Say("Rock trimmed. Deliver the stair materials.");
            return;
        }
        site.MountainStairStage = MountainStairStage.Built;
        world.DropJob(site, JobKind.Build);
        world.DropJob(site, JobKind.Haul);
        world.Play("place_building", site.Pos);
        world.Say("Steps built. Continue from the upper tread.");
    }

    internal static bool Valid(Thing t) => t.Kind != ThingKind.MountainStairs ||
        t.CaveFloor == null && t.Pos.IsFinite() && Terrain.OnMap(Terrain.TileAt(t.Pos)) && MountainStairSegment.ValidRotation(t.Rotation)
        && float.IsFinite(t.MountainStairBaseHeight) && t.MountainStairBaseHeight >= 0 && t.MountainStairBaseHeight <= 90
        && t.MountainStairBend is >= -MountainStairSegment.MaxBend and <= MountainStairSegment.MaxBend
        && (t.MountainStairStage switch {
            MountainStairStage.Marked => t.Progress is >= 0 and < CarvingWork,
            MountainStairStage.Carved => t.Progress == CarvingWork,
            MountainStairStage.Supplied => t.Progress is >= 0 and < FittingWork,
            MountainStairStage.Built => t.Progress == FittingWork,
            _ => false
        });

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
