using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A player's work on a support before Wood is spent and the frame seats.</summary>
public readonly record struct TimberSupportFitting(int MineId, int Depth, float Seconds) {
    internal bool Valid => MineId > 0 && Depth is >= MineSupports.Interval and <= MineSupports.LastSupport
        && Depth % MineSupports.Interval == 0 && Seconds is >= 0 and < MineSupports.FittingSeconds;
}

/// <summary>Supports stand at the start of each new section, measured in metres from the mouth.</summary>
internal static class MineSupports {
    internal const int Interval = 5, TimberLimit = 20;
    internal const float FittingSeconds = 1.2f, FrameSetback = .18f;
    // The 26 cm flanges have to clear the stones protruding at the top of the working face.
    internal const float SteelSetback = .43f;
    internal const int LastSupport = (int)(MinePassage.StarterLength + (MinePassage.ExcavationLimit - 1) * MinePassage.AdvancePerStone) / Interval * Interval;
    internal const string Timber = "wood";
    internal const string NeedsTimber = "Fit a Timber support from Building plans or put Wood in Supply for the crew.";
    internal const string NeedsSteel = "Bring a Steel beam to Supply. Choose Steel support from Building plans to fit it or assign a miner. Use Ignore safety to dig at a risk of collapse.";
    internal const string Fitting = "Waiting for a worker to fit a timber support.";
    internal const string PlayerFitting = "A player is fitting a timber support.";

    internal readonly record struct Site(Thing Mine, MinePassage Passage, int Depth) {
        internal Vector2 Position => Passage.At(Depth - (NeedsSteelAt(Mine, Depth) ? SteelSetback : FrameSetback));
    }

    internal static bool IsPlan(ThingKind kind) => kind is ThingKind.TimberSupport or ThingKind.SteelSupport;

    internal static int Bit(int depth) => 1 << (depth / Interval - 1);
    internal static bool HasTimber(Thing mine, int depth) => (mine.MineTimberSupports & Bit(depth)) != 0;
    internal static bool TimberAllowed(Thing mine, int depth) =>
        depth < TimberLimit || mine.MineSafety == MineSafety.DigPastTimberLimit;

    internal static bool NeedsSteelAt(Thing mine, int depth) =>
        mine.MineSafety == MineSafety.WorkSafely && depth >= TimberLimit;

    internal static bool HasSteel(Thing mine, int depth) => (mine.MineSteelSupports & Bit(depth)) != 0;
    private static bool InstalledAt(Thing mine, int depth) => HasTimber(mine, depth) || HasSteel(mine, depth);

    internal static int NearestInstalled(Thing mine, int depth) {
        for (; depth > 0; depth -= Interval) if (InstalledAt(mine, depth)) return depth;
        return 0;
    }

    internal static void Destroy(Thing mine, int depth) {
        mine.MineTimberSupports &= ~Bit(depth);
        mine.MineSteelSupports &= ~Bit(depth);
    }

    /// <summary>The first support a worker can fit in the open passage, including a gap left by earlier digging.</summary>
    internal static int NeededAt(Thing mine) {
        if (mine.MineSafety == MineSafety.DigWithoutSupports || Mines.Finished(mine)) return 0;
        for (int depth = Interval; depth <= LastSupport && depth <= MinePassage.Length(mine); depth += Interval)
            if (!(NeedsSteelAt(mine, depth) ? HasSteel(mine, depth) : InstalledAt(mine, depth))) return depth;
        return 0;
    }

    internal static int StockRoom(Thing mine) {
        int needed = 0;
        for (int depth = Interval; depth <= LastSupport; depth += Interval) if (!InstalledAt(mine, depth)) needed++;
        return Math.Max(0, needed - mine.Inventory[Timber]);
    }

    /// <summary>Chance for the section starting at this support point, based on the supports actually fitted.</summary>
    internal static float CollapseChance(Thing mine, int sectionStart) {
        bool deepTimber = false;
        for (int depth = Interval; depth <= sectionStart; depth += Interval) {
            if (!InstalledAt(mine, depth)) return .30f;
            if (depth >= TimberLimit && HasTimber(mine, depth)) deepTimber = true;
        }
        return deepTimber ? .05f : 0;
    }

    internal static bool Valid(Thing thing) {
        if (!Enum.IsDefined(thing.MineSafety)) return false;
        if (thing is not { Kind: ThingKind.Mine, MineStage: MineStage.Open })
            return thing.MineSafety == MineSafety.WorkSafely && thing.MineTimberSupports == 0 && thing.MineSteelSupports == 0;
        int timber = 0, steel = 0;
        for (int depth = Interval; depth <= LastSupport && depth <= MinePassage.Length(thing); depth += Interval) {
            timber |= Bit(depth);
            if (depth >= TimberLimit) steel |= Bit(depth);
        }
        return (thing.MineTimberSupports & ~timber) == 0 && (thing.MineSteelSupports & ~steel) == 0
            && (thing.MineTimberSupports & thing.MineSteelSupports) == 0
            && thing.Inventory != null && thing.Inventory.Count == thing.Inventory[Timber]
            && thing.Inventory.Count <= LastSupport / Interval;
    }
}
