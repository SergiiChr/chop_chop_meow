using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class FishPreparationSteps {
    /// <summary>Fish quantities and nutrition for checks only, pending settlement balance.</summary>
    internal static readonly FishPreparationBalance BalanceFixture = new(RawPerBatch: 2, CookedPerCookingBatch: 2,
        CookedPerCanningBatch: 2, TinCansPerBatch: 2, CannedPerBatch: 2, CookedHunger: 50, CannedHunger: 75);

    internal static void CatchOne(World world, Vector2 school) {
        int before = world.Backpack[FishingRod.RawFish];
        for (int attempt = 0; attempt < 6; attempt++) {
            FishingRodSteps.CastAndWaitForBite(world, school);
            Require(world.FishingRod.Reel(), "reeling in the bite window should land a catch or start a fight");
            if (world.Backpack[FishingRod.RawFish] == before + 1) return;
            Require(world.FishingRod.Cast is { Stage: FishingStage.Fighting }, "a larger fish should fight instead of coming in");
            SafeTick(world, 3, until: () => world.FishingRod.Cast == null);
            Require(world.FishingRod.Restring(), "the player should be able to fix the starter line and cast again");
        }
        Require(false, "the player should catch an ordinary fish from the school");
    }
}
