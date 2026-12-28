using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The finite ore at each cliff, including the shared layers deep in neighboring mines.</summary>
public static class MineOre {
    internal const int SurfaceDeposit = 64;
    internal const int ExposedDeposit = 134;
    private static readonly int[] ExposureLayers = [4, 13, 24, 38, 53, 70, 89, MinePassage.ExcavationLimit];

    /// <summary>The most of each item recoverable by working the entire mine at this cliff, before any mining or losses.</summary>
    public static IReadOnlyDictionary<string, int> MaximumRecoverableAt(World world, Cliff cliff) {
        int mineId = 0;
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            if (mine.Pos != cliff.MineSpot) continue;
            mineId = mine.Id;
            break;
        }
        var passage = new MinePassage(cliff, 0);
        var reserve = new Dictionary<string, int>();
        for (int i = 0; i < ExposureLayers.Length; i++) {
            var ore = OreAt(cliff, i);
            if (mineId != 0 && ore != cliff.Ore) {
                // An already exposed deposit can still hold the cliff's original ore, even when its reserve is spent.
                var at = Position(passage, i);
                foreach (var deposit in world.ThingsOf(cliff.Ore)) {
                    if (deposit.MineDepositOf != mineId || deposit.Pos != at) continue;
                    ore = deposit.Kind;
                    break;
                }
            }
            string item = World.ResourceItem(ore);
            reserve[item] = reserve.GetValueOrDefault(item) + ExposedDeposit;
        }
        return reserve;
    }

    private static ThingKind OreAt(Cliff cliff, int layer) =>
        layer >= ExposureLayers.Length - 2 && cliff.DeepOre is ThingKind deep ? deep : cliff.Ore;

    internal static Vector2 SurfacePosition(Cliff cliff, float side) =>
        cliff.Center + cliff.Face * 2.6f + cliff.Along * (side * 3.5f);

    private static Vector2 Position(MinePassage passage, int index) =>
        passage.At(MinePassage.StarterLength + ExposureLayers[index] * MinePassage.AdvancePerStone - .65f, index % 2 == 0 ? -1.05f : 1.05f);

    internal static void Expose(World world, Thing mine) {
        int index = System.Array.IndexOf(ExposureLayers, mine.MineExcavated);
        if (index < 0) return;
        var passage = new MinePassage(mine);
        world.Add(OreAt(passage.Cliff, index), Position(passage, index), ExposedDeposit).MineDepositOf = mine.Id;
    }

    /// <summary>Each opened layer still has its deposit record, including after its last piece has been mined.</summary>
    internal static bool Valid(ThingList things) {
        var expected = new Dictionary<(int Mine, Vector2 Position), (ThingKind Planned, ThingKind Original)>();
        foreach (var mine in things.Of(ThingKind.Mine)) {
            if (mine.MineExcavated < ExposureLayers[0]) continue;
            var passage = new MinePassage(mine);
            for (int i = 0; i < ExposureLayers.Length && ExposureLayers[i] <= mine.MineExcavated; i++)
                expected.Add((mine.Id, Position(passage, i)), (OreAt(passage.Cliff, i), passage.Cliff.Ore));
        }
        foreach (var deposit in things) {
            if (deposit.MineDepositOf == 0) continue;
            if (!expected.Remove((deposit.MineDepositOf, deposit.Pos), out var ores)
                || (deposit.Kind != ores.Planned && deposit.Kind != ores.Original)
                || deposit.CaveFloor != null || deposit.Remaining is < 0 or > ExposedDeposit) return false;
        }
        return expected.Count == 0;
    }
}
