using System;
using Godot;

namespace ChopChopMeow;

public sealed partial class TunnelProject {
    /// <summary>Hours of shovelling in the clearing stage, counting its last part-hour as one.</summary>
    private int ClearingHours => (int)MathF.Ceiling(StageSeconds / world.Data.HourSeconds);
    internal int PileLimit => 2 + 2 * ClearingHours;

    /// <summary>Batches the clearing has finished: one an hour, and the last part-hour once the stage's work is done.</summary>
    private int BatchesDone(Thing site) =>
        site.Progress >= StageSeconds ? ClearingHours : (int)(site.Progress / world.Data.HourSeconds);

    /// <summary>Puts the batches finished since <paramref name="before"/> on the piles, and says whether there were any.</summary>
    private bool AddRubble(Thing site, float before) {
        int done = BatchesDone(site);
        bool added = false;
        for (int batch = (int)(before / world.Data.HourSeconds) + 1; batch <= done; batch++) {
            // A whole hour fills both piles. The last part-hour fills the share the growing piles showed.
            float share = Math.Min(1, StageSeconds / world.Data.HourSeconds - (batch - 1));
            int second = (int)(share * TunnelJobs.SecondPileCapacity);
            int first = (int)(share * (TunnelJobs.RubbleStack - TunnelJobs.SecondPileCapacity));
            if (first + second == 0) continue;
            AddBatch(site, batch, first, second);
            added = true;
        }
        return added;
    }

    /// <summary>The first two piles stay at the first batch. Each overlapping batch leaves another pair behind its own face.</summary>
    private void AddBatch(Thing site, int batch, int first, int second) {
        if (site.TunnelRubble == 0) {
            site.TunnelRubbleAt = BatchProgress(batch);
            site.TunnelRubbleSecond = second;
        } else {
            if (site.TunnelPiles == null) {
                site.TunnelPiles = new int[PileLimit];
                site.TunnelPiles[0] = site.TunnelRubble - site.TunnelRubbleSecond;
                site.TunnelPiles[1] = site.TunnelRubbleSecond;
                site.TunnelRubbleSecond = 0;
            }
            site.TunnelPiles[2 * batch] = first;
            site.TunnelPiles[2 * batch + 1] = second;
        }
        site.TunnelRubble += first + second;
    }

    /// <summary>How far along the stage a batch ends, where its piles lie.</summary>
    private float BatchProgress(int batch) => Math.Min(1, batch * world.Data.HourSeconds / StageSeconds);

    internal static int RubbleInPile(Thing site, int pile) => site.TunnelPiles is { } piles
        ? piles[pile - 1] : pile == 1 ? site.TunnelRubble - site.TunnelRubbleSecond : site.TunnelRubbleSecond;

    internal static void TakeRubble(Thing site, int pile, int amount) {
        if (site.TunnelPiles is { } piles) piles[pile - 1] -= amount;
        else if (pile == 2) site.TunnelRubbleSecond -= amount;
        site.TunnelRubble -= amount;
        if (site.TunnelRubble > 0) return;
        site.TunnelRubbleAt = 0;
        site.TunnelPiles = null;
    }

    internal Vector2 RubblePile(Thing site, int pile) {
        float progress = pile <= 2 ? site.TunnelRubbleAt : BatchProgress((pile - 1) / 2);
        return PileAt(progress * TunnelTerrain.Length, pile);
    }

    internal Vector2 GrowingPile(int side) => PileAt(ClearedLength, side);

    private static Vector2 PileAt(float face, int pile) =>
        TunnelTerrain.At(Math.Max(-3.15f, face - 2.1f), (pile & 1) == 1 ? -.82f : .82f);

    internal int GrowingPileCount(Thing site, int side) {
        if (site.TunnelStage != TunnelStage.ClearRubble || site.Progress >= StageSeconds) return 0;
        int batch = side == 1 ? TunnelJobs.RubbleStack - TunnelJobs.SecondPileCapacity : TunnelJobs.SecondPileCapacity;
        return (int)(site.Progress % world.Data.HourSeconds * batch / world.Data.HourSeconds);
    }

    private bool ValidRubble(Thing site) {
        int total = site.TunnelRubble;
        if (total == 0) return site.TunnelRubbleAt == 0 && site.TunnelRubbleSecond == 0 && site.TunnelPiles == null;
        if (total < 0 || site.TunnelStage != TunnelStage.ClearRubble || !float.IsFinite(site.TunnelRubbleAt)
            || site.TunnelRubbleAt <= 0 || site.TunnelRubbleAt > site.Progress / StageSeconds) return false;
        if (site.TunnelPiles is not { } piles) return total <= TunnelJobs.RubbleStack
            && site.TunnelRubbleSecond >= 0 && site.TunnelRubbleSecond <= Math.Min(total, TunnelJobs.SecondPileCapacity);
        if (piles.Length != PileLimit || site.TunnelRubbleSecond != 0) return false;
        int sum = 0;
        for (int i = 0; i < piles.Length; i++) {
            int max = i == 0 ? TunnelJobs.RubbleStack : i % 2 == 1 ? TunnelJobs.SecondPileCapacity
                : TunnelJobs.RubbleStack - TunnelJobs.SecondPileCapacity;
            if (piles[i] < 0 || piles[i] > max || piles[i] > 0 && i / 2 > BatchesDone(site)) return false;
            sum += piles[i];
        }
        return sum == total && piles[0] + piles[1] <= TunnelJobs.RubbleStack;
    }
}
