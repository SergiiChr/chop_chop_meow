using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Stages a cast beam outside the portal, then fits it across the roof after two workers bring it in.</summary>
internal sealed class MineSteelSupports(World world) {
    internal const string FirstFitted = "first_steel_support_fitted";
    internal const float SupplyDepth = -3.7f;
    internal const float FitSeconds = 3;
    private const float SupplyReach = .55f;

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

    internal bool Fetch(Worker miner, Thing mine, int depth) {
        if (mine.MineFittingBeam != 0) return false;
        var passage = new MinePassage(mine);
        var beam = Available(passage);
        if (beam == null) return false;
        var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
        // The leading carrier can stand entirely in the open passage while the crew seats the beam.
        float stagingDepth = depth - load.CarrierDistance - .46f;
        return world.HeavyCarry.StartMineSupport(beam, miner, mine, depth, new(passage.At(stagingDepth), Along(passage, beam.Rotation)));
    }

    internal string Status(Thing mine) {
        if (mine.MineFittingBeam != 0) return "The crew is carrying or fitting a steel support.";
        return Available(new(mine)) == null ? MineSupports.NeedsSteel
            : "Steel beam ready. A miner and a second available worker are needed to fit it.";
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
        foreach (var beam in world.ThingsOf(ThingKind.SteelBeam)) {
            if (beam.HeavyOrderBy != 0) continue;
            // The route from Supply through the portal can also hold a beam set down for a break or a save.
            if (beam.Pos.DistanceSquaredTo(supply) < SupplyReach * SupplyReach || passage.Contains(beam.Pos)
                || passage.Depth(beam.Pos) is >= SupplyDepth and < 0 && Math.Abs(passage.Across(beam.Pos)) < SupplyReach) return beam;
        }
        return null;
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
        world.Play("place_building", new MinePassage(mine).At(depth));
        if (world.S.Milestones.Add(FirstFitted)) FirstSupportFitted?.Invoke(mine, depth);
    }
}
