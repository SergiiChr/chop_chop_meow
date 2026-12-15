using ChopChopMeow;
using static Checks;
using static SetupSteps;

internal static class GrainMillSteps {
    internal static void LoadMill(World world, Thing mill, string item, int count) {
        Give(world, item, count);
        Require(world.LoadInput(mill, item, count) == count, $"The player should load {count} {item} into the Grain mill.");
    }

    internal static void PourMillWater(World world, Thing mill, int liters) {
        var water = GiveVessel(world, Bucket.Item, Water.Liquid, liters);
        int before = mill.Inventory[Water.Liquid];
        Require(world.LoadInput(mill, water, 1) == 1 && mill.Inventory[Water.Liquid] == before + liters,
            $"Pouring a bucket should add {liters} liters of water to the Grain mill.");
    }

    internal static void FitMillEngine(World world, Thing mill) {
        Give(world, SteamEngines.Item);
        world.GrainMills.SetEngine(mill, fit: true);
        Require(mill.GrainMillEngine is { Installed: true } && world.Backpack[SteamEngines.Item] == 0,
            "Fitting the engine should move it out of the backpack into the Grain mill.");
    }
}
