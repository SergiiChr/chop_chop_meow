using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Stages a cast beam outside the portal, then fits it across the roof after two workers bring it in.</summary>
internal sealed class MineSteelSupports(World world) {
    internal const string FirstFitted = "first_steel_support_fitted";
    internal const float FitSeconds = 3;
    private const float SupplyDepth = -3.7f, OuterDrop = -4.85f, OuterSide = 2.7f, SupplyReach = .55f;
    private static HeavyLoad Load => SteelSupportFitting.Load;
    // Depth and offset across the approach. The usual drop is centred. Older sites can have something built there.
    private static readonly Vector2[] SupplySpots = [
        new(SupplyDepth, 0), new(SupplyDepth, -1.6f), new(SupplyDepth, 1.6f),
        new(SupplyDepth, -OuterSide), new(SupplyDepth, OuterSide), new(-.15f, 0),
        new(OuterDrop, -OuterSide), new(OuterDrop, OuterSide)
    ];
    internal static readonly IReadOnlyDictionary<string, int> Materials = new Dictionary<string, int> { [IndustrialCokeFurnace.Beam] = 1 };

    /// <summary>Runs on the host once for the settlement, after a beam is fitted.</summary>
    internal event Action<Thing, int>? FirstSupportFitted;

    internal static bool CanSupply(Thing mine) => mine is { Kind: ThingKind.Mine, MineStage: MineStage.Open }
        && !Mines.Finished(mine);

    internal static CarryPose? SupplyPose(Thing mine, Thing beam, CarryClearance clearance) {
        var passage = new MinePassage(mine);
        float angle = Along(passage, beam.Rotation);
        var threshold = new CarryPose(passage.At(.45f), angle);
        var usual = new CarryPose(passage.At(SupplyDepth), angle);
        if (clearance.Between(usual, threshold)) return usual;

        var from = new CarryPose(beam.Pos, beam.Rotation);
        var route = new List<CarryPose>();
        foreach (var spot in SupplySpots) {
            var pose = new CarryPose(passage.At(spot.X, spot.Y), angle);
            if (!clearance.Fits(pose) || !CanCarryTo(clearance, pose, threshold, route)) continue;
            if (CanCarryTo(clearance, from, pose, route)) return pose;
        }
        return null;
    }

    private static bool CanCarryTo(CarryClearance clearance, CarryPose from, CarryPose to, List<CarryPose> route) {
        route.Clear();
        var search = new HeavyCarryRoute(clearance, from, to.At, to.Angle);
        return search.Begin(route) == WalkSearch.Result.Found || search.Continue(route, 4096) == WalkSearch.Result.Found;
    }

    internal bool ClearsSupply(ThingKind kind, Vector2 at, float rotation) {
        if (!World.WalkBlockers.Contains(kind)) return true;
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            if (Mines.Finished(mine)) continue;
            var passage = new MinePassage(mine);
            float outside = SupplyDepth - Load.CarrierDistance - CarryClearance.BodyRadius;
            if (TouchesApproach(kind, at, rotation, passage.At(outside), passage.Mouth)) return false;
            // A delivered beam may be off to one side at an older site. Keep room to lift it again after a save.
            foreach (var beam in world.ThingsOf(ThingKind.SteelBeam)) {
                if (!AtSupply(passage, beam.Pos)) continue;
                var reach = Vector2.FromAngle(beam.Rotation) * Load.CarrierDistance;
                if (TouchesApproach(kind, at, rotation, beam.Pos - reach, beam.Pos + reach)) return false;
            }
        }
        return true;
    }

    private static bool TouchesApproach(ThingKind kind, Vector2 at, float rotation, Vector2 from, Vector2 to) {
        float radius = kind switch {
            ThingKind.Workshop => new Vector2(WorkshopSite.HalfWidth, WorkshopSite.HalfLength).Length() + CaveMap.BodyRadius,
            ThingKind.IndustrialCokeFurnace => IndustrialCokeFurnace.ApproachRadius,
            ThingKind.SawingStation => SawingStation.WalkHalfSize.Length(),
            _ => World.Footprint(kind)
        };
        if (Touches(at, radius)) return true;
        return kind == ThingKind.Reinforced && Touches(at + World.BellowsFootprintOffset.Rotated(rotation), World.BellowsFootprintRadius);

        bool Touches(Vector2 center, float footprint) {
            float reach = footprint + CarryClearance.BodyRadius;
            return center.DistanceSquaredTo(Geometry2D.GetClosestPointToSegment(center, from, to)) < reach * reach;
        }
    }

    private static float Along(MinePassage passage, float nearAngle) {
        float angle = passage.Inward.Angle();
        return Math.Abs(Mathf.AngleDifference(nearAngle, angle)) <= Mathf.Pi / 2 ? angle : angle + Mathf.Pi;
    }

    internal bool Fetch(Worker miner, Thing mine, int depth) => Start(miner, new(mine, new(mine), depth));

    internal string? PlacementBlock(MineSupports.Site site) {
        if (MineSupports.HasSteel(site.Mine, site.Depth)) return "There is already a steel support here.";
        if (site.Depth < MineSupports.TimberLimit) return "Fit timber in this part of the mine.";
        if (!CanFit(site.Mine, site.Depth)) return "Choose the next steel support point in Work safely.";
        if (site.Mine.MineFittingBeam != 0) return "The Steel beam is already being fitted.";
        if (world.S.Actor.TimberFitting != null || Barrel.In(world.S.Backpack) != null) return "You need both hands free to fit the Steel beam.";
        return Available(site.Passage) == null ? "Bring a Steel beam to Supply first." : null;
    }

    internal void BeginPlayerFitting(MineSupports.Site site) => Start(null, site);

    private bool Start(Worker? miner, MineSupports.Site site) {
        if (site.Mine.MineFittingBeam != 0) return false;
        var beam = Available(site.Passage);
        if (beam == null) return false;
        // The leading carrier can stand entirely in the open passage while the crew seats the beam.
        float stagingDepth = SteelSupportFitting.StagingDepth(site.Depth);
        var staging = new CarryPose(site.Passage.At(stagingDepth), Along(site.Passage, beam.Rotation));
        return world.HeavyCarry.StartMineSupport(beam, miner, site.Mine, site.Depth, staging);
    }

    internal string Status(Thing mine) {
        if (mine.MineFittingBeam != 0) return "The carriers are taking the Steel beam to the support point or fitting it.";
        return Available(new(mine)) == null ? MineSupports.NeedsSteel
            : "Steel beam ready. Fit it with a helper or assign a miner.";
    }

    internal int Supplied(Thing mine) {
        var passage = new MinePassage(mine);
        int count = 0;
        foreach (var beam in world.ThingsOf(ThingKind.SteelBeam))
            if (!beam.HeavyCarried && AtSupply(passage, beam.Pos)) count++;
        return count;
    }

    private static bool AtSupply(MinePassage passage, Vector2 at) {
        if (passage.Depth(at) < OuterDrop - SupplyReach || Math.Abs(passage.Across(at)) > OuterSide + SupplyReach) return false;
        foreach (var spot in SupplySpots)
            if (at.DistanceSquaredTo(passage.At(spot.X, spot.Y)) < SupplyReach * SupplyReach) return true;
        return false;
    }

    private Thing? Available(MinePassage passage) {
        Thing? interrupted = null;
        foreach (var beam in world.ThingsOf(ThingKind.SteelBeam)) {
            if (beam.HeavyOrderBy != 0) continue;
            if (AtSupply(passage, beam.Pos)) return beam;
            float depth = passage.Depth(beam.Pos);
            // The route from Supply through the portal can hold a beam set down for a break or a save.
            if (!passage.Contains(beam.Pos) && (depth < OuterDrop - SupplyReach || depth >= 0 || Math.Abs(passage.Across(beam.Pos)) >= OuterSide + SupplyReach)) continue;
            float reach = Math.Abs(Vector2.FromAngle(beam.Rotation).Dot(passage.Inward)) * Load.CarrierDistance + CarryClearance.BodyRadius;
            if (depth + reach < passage.OpenLength) interrupted ??= beam;
        }
        return interrupted;
    }

    internal static bool CanFit(Thing mine, int depth) =>
        MineSupports.NeedsSteelAt(mine, depth) && MineSupports.NeededAt(mine) == depth;

    internal SteelSupportFitting? Fitting(Thing beam) {
        if (!beam.HeavyCarried || beam.Progress <= 0) return null;
        foreach (var mine in world.ThingsOf(ThingKind.Mine))
            if (mine.MineFittingBeam == beam.Id) return new(new(mine), MineSupports.NeededAt(mine), beam.Progress);
        return null;
    }

    internal void Fit(Thing mine, int depth, Thing beam) {
        int bit = MineSupports.Bit(depth);
        mine.MineTimberSupports &= ~bit;
        mine.MineSteelSupports |= bit;
        mine.Rounds++;
        world.S.Things.Remove(beam);
        world.S.Remembered.Remove(beam.Id);
        world.Play("place_building", new MinePassage(mine).At(depth - MineSupports.SteelSetback));
        if (world.S.Milestones.Add(FirstFitted)) FirstSupportFitted?.Invoke(mine, depth);
    }
}
