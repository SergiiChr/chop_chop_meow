using ChopChopMeow;
using Godot;
using static BerryPlantingSteps;
using static Checks;
using static DeerSteps;
using static ReplantingSteps;
using static SetupSteps;
using static WorldSteps;

public static class BerryPlantingChecks {
    public static void Run(GameData data) {
        Test(CheckPlantingConsumesBerriesFertilizerAndWaterOnlyTogether, data);
        Test(CheckFirstFruitSurvivesLoadingAndUsesTheMatureHarvestCycle, data);
        Test(CheckGatherersBringBerriesFromAPlantedBushToStorage, data);
        Test(CheckDeerBrowsePlantedBushesAndLeaveHoofprintsOvernight, data);
        Test(CheckFirstFruitDueInWinterWaitsForSpring, data);
        Test(CheckAPlantedBushKeepsPickableBerriesInWinter, data);
    }

    private static void CheckPlantingConsumesBerriesFertilizerAndWaterOnlyTogether(GameData data) {
        var world = EmptyWorld(data);
        var hole = DigHole(world);
        string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 7);
        Give(world, "berries", 9); Give(world, "fertilizer");
        Require(BerryPlanting.Plant(world, hole, bucket, 5) == null && world.Backpack["berries"] == 9,
            "nine berries should leave the hole and supplies as they are");
        Give(world, "berries");
        Drop(world, "fertilizer");
        Require(BerryPlanting.Plant(world, hole, bucket, 5) == null && world.Backpack["berries"] == 10 &&
            Vessels.LitersIn(world.Backpack, bucket) == 7, "planting without fertilizer should spend neither berries nor water");
        Give(world, "fertilizer");
        string bottle = GiveWater(world);
        Require(BerryPlanting.Plant(world, hole, bottle, 5) == null && world.Backpack["berries"] == 10 &&
            world.Backpack["fertilizer"] == 1 && Vessels.LitersIn(world.Backpack, bottle) == 3 && world.Find(hole.Id) == hole,
            "an initial watering short of the required amount should spend nothing");
        var bush = BerryPlanting.Plant(world, hole, bucket, 5);
        Require(bush is { Kind: ThingKind.Berries, Remaining: 0 } && bush.Pos == PlantingGround &&
            world.Find(hole.Id) == null && world.Backpack["berries"] == 0 && world.Backpack["fertilizer"] == 0 &&
            Vessels.LitersIn(world.Backpack, bucket) == 2,
            "planting with every supply should replace the hole with a fruitless bush and consume the exact quantities");
        Give(world, "berries", 10); Give(world, "fertilizer");
        string secondBucket = GiveVessel(world, Bucket.Item, Water.Liquid, 5);
        Require(BerryPlanting.Plant(world, hole, secondBucket, 5) == null && world.Backpack["berries"] == 10 &&
            world.Backpack["fertilizer"] == 1 && Vessels.LitersIn(world.Backpack, secondBucket) == 5,
            "retrying a used hole with fresh supplies should spend nothing");
    }

    private static void CheckFirstFruitSurvivesLoadingAndUsesTheMatureHarvestCycle(GameData data) {
        var world = EmptyWorld(data);
        var bush = PlantABerryBush(world, DigHole(world));
        SkipClock(world, data.DaySeconds);
        var id = bush.Id;
        string saved = world.Serialize();
        SkipClock(world, data.DaySeconds);
        world.Tick(0);
        Require(bush.Remaining == 24, "the original bush should bear fruit before restoring the growing bush");
        world.Deserialize(saved);
        bush = world.Find(id)!;
        SkipClock(world, data.DaySeconds - 1);
        world.Tick(0);
        world.Gather(bush, data.GatherSeconds * 2);
        Require(bush.Remaining == 0 && world.Backpack["berries"] == 0 && world.GatherBlock(bush) != null,
            "a reloaded bush should still be growing a second before its second full day");
        world.Tick(1);
        Require(bush.Remaining == 24 && world.GatherBlock(bush) == null,
            "a bush should have its first 24 berries after two full days");

        world.Gather(bush, data.GatherSeconds * 2);
        Require(world.Backpack["berries"] > 0 && bush.Remaining is > 0 and < 24,
            "the player should pick first fruit like berries from any mature bush");
        world.Tick(0);
        SkipClock(world, data.DaySeconds - 1);
        world.Tick(0);
        Require(bush.Remaining < 24, "a partly harvested bush should stay partly picked for one day");
        world.Tick(1);
        Require(bush.Remaining == 24, "the mature cycle should refill a bush a day after the first pick");
    }

    private static void CheckGatherersBringBerriesFromAPlantedBushToStorage(GameData data) {
        var world = EmptyWorld(data);
        var bush = PlantABerryBush(world, DigHole(world));
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, bush.Pos + new Vector2(3, 0)));
        var worker = AddWorker(world, bush.Pos);
        Give(world, Inventory.Coins, 40);
        world.GiveGatherOrder(worker, ThingKind.Berries);
        SkipClock(world, data.DaySeconds + data.HourSeconds + data.MorningFerrySeconds);
        Work(world, 10);
        Require(bush.Remaining == 0 && worker.Bag["berries"] == 0 && chest.Inventory["berries"] == 0,
            "a gather order should leave a growing bush alone");
        SkipClock(world, data.DaySeconds);
        Work(world, 200, () => chest.Inventory["berries"] > 0);
        Require(chest.Inventory["berries"] > 0 && bush.Remaining < 24,
            "the queued gather order should find the first fruit and the worker should deliver it to storage");
    }

    private static void CheckDeerBrowsePlantedBushesAndLeaveHoofprintsOvernight(GameData data) {
        var world = EmptyWorld(data);
        KeepDeerInMountains(world);
        SkipClock(world, data.DaySeconds * .20f);
        var at = NearCamp.Round();
        EquipShovel(world);
        world.Player = at + Vector2.Right;
        var bush = PlantABerryBush(world, DigHole(world, at));
        world.Player = at + Terrain.Seaward * 12;
        // Start the first visit just before the bush's second full day, so the clock jump cannot age a visitor out.
        SkipClock(world, 2 * data.DaySeconds - 5);
        SafeTick(world, 4);
        Require(bush.Remaining == 0 && world.Deer.Hoofprints.Count == 0, "the growing bush should have no berries or hoofprints");
        var trail = UntilHoofprints(world, bush);
        Require(bush.Remaining == 21 && trail.Pos.DistanceTo(bush.Pos) <= 1.25f,
            "a deer should take three berries from a mature planted bush and leave hoofprints within reach");
        SkipClock(world, world.Day * data.DaySeconds + data.HourSeconds * 5 - world.Time);
        world.Tick(0);
        Require(world.Deer.Hoofprints.Contains(trail), "the hoofprints should still be visible the following morning");
    }

    private static void CheckFirstFruitDueInWinterWaitsForSpring(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 89 * data.DaySeconds);
        var bush = PlantABerryBush(world, DigHole(world));
        SkipClock(world, 92 * data.DaySeconds - world.Time);
        world.Tick(0);
        Require(world.Season == Season.Winter && bush.Remaining == 0 && world.GatherBlock(bush)?.Contains("spring") == true,
            "a first crop due during winter should wait for spring");
        SkipClock(world, 120 * data.DaySeconds - world.Time - 1);
        world.Tick(1);
        Require(world.Season == Season.Spring && bush.Remaining == 24,
            "the bush should bear its overdue first fruit when spring begins");
    }

    private static void CheckAPlantedBushKeepsPickableBerriesInWinter(GameData data) {
        var world = EmptyWorld(data);
        var bush = PlantABerryBush(world, DigHole(world));
        SkipClock(world, 2 * data.DaySeconds);
        world.Tick(0);
        Require(bush.Remaining == 24, "the bush should fruit before winter");
        SkipClock(world, 90 * data.DaySeconds - world.Time);
        world.Gather(bush, data.GatherSeconds * 2);
        Require(bush.Remaining == 20 && world.Backpack["berries"] == 4 && world.GatherBlock(bush) == null,
            "the player should pick winter leftovers from a planted bush");
        world.Tick(0);
        SkipClock(world, 2 * data.DaySeconds);
        world.Tick(0);
        Require(bush.Remaining == 20, "the remaining berries should stay put through winter without refilling");
        SkipClock(world, 120 * data.DaySeconds - world.Time - 1);
        world.Tick(1);
        Require(bush.Remaining == 24, "the partly picked bush should refill in spring");
    }
}
