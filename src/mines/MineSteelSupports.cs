using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Stages a cast beam outside the portal, then fits it across the roof after two workers bring it in.</summary>
internal sealed class MineSteelSupports(World world) {
    internal const string FirstFitted = "first_steel_support_fitted";
    internal const float SupplyDepth = -3.7f;
    internal const float FitSeconds = 3;
    private const float SupplyReach = .55f;
    internal static readonly IReadOnlyDictionary<string, int> Materials = new Dictionary<string, int> { [IndustrialCokeFurnace.Beam] = 1 };

    /// <summary>Runs on the host once for the settlement, after a beam is fitted.</summary>
    internal event Action<Thing, int>? FirstSupportFitted;

    internal static bool CanSupply(Thing mine) => mine is { Kind: ThingKind.Mine, MineStage: MineStage.Open }
        && !Mines.Finished(mine);

    internal static CarryPose SupplyPose(Thing mine, Thing beam) {
        var passage = new MinePassage(mine);
        return new(passage.At(SupplyDepth), Along(passage, beam.Rotation));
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
        var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
        // The leading carrier can stand entirely in the open passage while the crew seats the beam.
        float stagingDepth = site.Depth - load.CarrierDistance - .46f;
        var staging = new CarryPose(site.Passage.At(stagingDepth), Along(site.Passage, beam.Rotation));
        return world.HeavyCarry.StartMineSupport(beam, miner, site.Mine, site.Depth, staging);
    }

    internal string Status(Thing mine) {
        if (mine.MineFittingBeam != 0) return "The carriers are taking the Steel beam to the support point or fitting it.";
        return Available(new(mine)) == null ? MineSupports.NeedsSteel
            : "Steel beam ready. Fit it with a helper or assign a miner.";
    }

    internal int Supplied(Thing mine) {
        var at = new MinePassage(mine).At(SupplyDepth);
        int count = 0;
        foreach (var beam in world.ThingsOf(ThingKind.SteelBeam))
            if (!beam.HeavyCarried && beam.Pos.DistanceSquaredTo(at) < SupplyReach * SupplyReach) count++;
        return count;
    }

    private Thing? Available(MinePassage passage) {
        var supply = passage.At(SupplyDepth);
        Thing? interrupted = null;
        var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
        foreach (var beam in world.ThingsOf(ThingKind.SteelBeam)) {
            if (beam.HeavyOrderBy != 0) continue;
            if (beam.Pos.DistanceSquaredTo(supply) < SupplyReach * SupplyReach) return beam;
            float depth = passage.Depth(beam.Pos);
            // The route from Supply through the portal can hold a beam set down for a break or a save.
            if (!passage.Contains(beam.Pos) && (depth < SupplyDepth || depth >= 0 || Math.Abs(passage.Across(beam.Pos)) >= SupplyReach)) continue;
            float reach = Math.Abs(Vector2.FromAngle(beam.Rotation).Dot(passage.Inward)) * load.CarrierDistance + .29f;
            if (depth + reach < passage.OpenLength) interrupted ??= beam;
        }
        return interrupted;
    }

    internal static bool CanFit(Thing mine, int depth) =>
        MineSupports.NeedsSteelAt(mine, depth) && MineSupports.NeededAt(mine) == depth;

    internal void Fit(Thing mine, int depth, Thing beam) {
        int bit = MineSupports.Bit(depth);
        mine.MineTimberSupports &= ~bit;
        mine.MineSteelSupports |= bit;
        mine.Rounds++;
        world.S.Things.Remove(beam);
        world.S.Remembered.Remove(beam.Id);
        world.Play("place_building", new MinePassage(mine).At(depth - MineSupports.FrameSetback));
        if (world.S.Milestones.Add(FirstFitted)) FirstSupportFitted?.Invoke(mine, depth);
    }
}
