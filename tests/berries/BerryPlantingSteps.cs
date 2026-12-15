using ChopChopMeow;
using static Checks;
using static SetupSteps;

internal static class BerryPlantingSteps {
    /// <summary>Exercises the planting rules through a dug hole in a fixture while the player controls are undecided.</summary>
    public static Thing PlantABerryBush(World world, Thing hole) {
        Give(world, "berries", 10);
        Give(world, "fertilizer");
        int emptyBuckets = world.Backpack[Bucket.Item];
        string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 5);
        var bush = BerryPlanting.Plant(world, hole, bucket, 5);
        Require(bush != null && world.Find(hole.Id) == null && world.Backpack[Bucket.Item] == emptyBuckets + 1,
            "planting should leave a berry bush at the hole and an empty bucket in the backpack");
        return bush!;
    }
}
