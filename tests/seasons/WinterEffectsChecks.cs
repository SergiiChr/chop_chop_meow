using ChopChopMeow;
using Godot;
using static Checks;
using static FarmSteps;
using static SetupSteps;
using static WorldSteps;

public static class WinterEffectsChecks {
    public static void Run(GameData data) {
        Test(CheckFirstWinterLeavesGrowingAndRipeCropsForNormalCleanup, data);
        Test(CheckWinterBerriesCanBePickedAndRegrowInSpring, data);
        Test(CheckWorkersCanGatherLeftoverWinterBerries, data);
        Test(CheckWinterSavesKeepDamageAndCleanupWork, data);
    }

    private static void CheckFirstWinterLeavesGrowingAndRipeCropsForNormalCleanup(GameData data) {
        var (world, compost, growing) = FarmBesideCompost(data);
        var ripe = world.Add(ThingKind.Farm, growing.Pos + new Vector2(6, 0));
        var empty = world.Add(ThingKind.Farm, growing.Pos + new Vector2(0, 6));
        ripe.FarmStage = FarmStage.Ripe;
        ripe.Progress = 17;
        StockNextSowing(world, growing);
        Give(world, Inventory.Coins, 25);
        var worker = AddWorker(world, growing.Pos);
        SafeTick(world, 1);
        Give(world, "wheat_seeds", 1); Give(world, "fertilizer", 1);
        StockNextSowing(world, growing);

        SkipClock(world, 90 * data.DaySeconds - world.Time - 1);
        UseDryWeather(world);
        empty.Inventory.Add(Water.Liquid, 12);
        Require(world.Season == Season.Autumn && growing.FarmStage == FarmStage.Growing && ripe.FarmStage == FarmStage.Ripe,
            "the last night of autumn should keep both crops alive");
        RunUntilDawn(world);
        Require(world is { Day: 91, Season: Season.Winter } && growing.FarmStage == FarmStage.Dead && ripe.FarmStage == FarmStage.Dead,
            "winter's first dawn should leave both growing and ripe crops dead in their plots");
        Require(ripe.Progress == 0 && ripe.Output!.Count == 0 && empty.FarmStage == FarmStage.Fallow && empty.Output!.Count == 0,
            "frost should replace harvest progress with cleanup work and leave bare soil alone");
        Require(world.Farms.WaterLevel(empty) is > 11.9 and < 12, "excess water on the bare plot should still drain in winter");

        world.SetDuty(worker, growing, JobKind.Farm, true);
        world.SetDuty(worker, growing, JobKind.Haul, true);
        Work(world, 2 * data.DaySeconds, () => compost.Inventory["fertilizer"] == 1);
        Require(compost.Inventory["fertilizer"] == 1 && growing.Rounds == 0 && growing.Output!.Count == 0,
            "workers should clear the crop and compost its Organic waste without counting a harvest");
        Require(growing.FarmStage == FarmStage.Fallow && growing.Inventory["wheat_seeds"] == 1 && growing.Inventory["fertilizer"] == 1,
            "seeds and fertilizer already in a cleared plot should wait to sow until winter ends");

        SkipClock(world, 120 * data.DaySeconds - world.Time - 1);
        RunUntilDawn(world);
        Require(world.Season == Season.Spring && growing.FarmStage == FarmStage.Growing,
            "the cleared plot should sow what it was holding when spring starts");
    }

    private static void CheckWinterBerriesCanBePickedAndRegrowInSpring(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        var bush = world.Add(ThingKind.Berries, world.Player, 8);
        SkipClock(world, 90 * data.DaySeconds - world.Time - 1);
        RunUntilDawn(world);
        Require(world.Season == Season.Winter && bush.Remaining == 8 && world.GatherBlock(bush) == null,
            "berries already on the bush should still be available at the first winter dawn");
        world.Gather(bush, data.GatherSeconds);
        Require(bush.Remaining == 4 && world.Backpack["berries"] == 4, "the player should be able to pick some of the leftover berries");
        RunUntil(world, world.Time + data.BerryRegrowSeconds + 2);
        Require(bush.Remaining == 4, "a partially picked bush should keep only its leftover berries past the usual regrowth time");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var loadedBush = loaded.Find(bush.Id)!;
        Require(loaded.Season == Season.Winter && loadedBush.Remaining == 4 && loaded.GatherBlock(loadedBush) == null,
            "the winter save should still have the same berries available to pick");
        loaded.Gather(loadedBush, data.GatherSeconds);
        SafeTick(loaded, 1);
        Require(loadedBush.Remaining == 0 && loaded.Backpack["berries"] == 8 && loaded.GatherBlock(loadedBush)?.Contains("spring") == true,
            "the player should be able to pick the bush clean and see when it will fruit again");
        SkipClock(loaded, 120 * data.DaySeconds - loaded.Time - 1);
        RunUntil(loaded, loaded.Time + .5f);
        Require(loadedBush.Remaining == 0, "an empty bush should stay empty on the last night of winter");
        RunUntilDawn(loaded);
        Require(loaded.Season == Season.Spring && loadedBush.Remaining == 24 && loaded.GatherBlock(loadedBush) == null,
            "the bush should replenish when spring allows its overdue berries to grow");
    }

    private static void CheckWorkersCanGatherLeftoverWinterBerries(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        var bush = world.Add(ThingKind.Berries, world.Player, 8);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, world.Player + new Vector2(3, 0)));
        var worker = AddWorker(world, bush.Pos);
        Give(world, Inventory.Coins, 25);
        SkipClock(world, 90 * data.DaySeconds - world.Time - 1);
        RunUntilDawn(world);

        world.GiveGatherOrder(worker, ThingKind.Berries);
        Work(world, data.GatherSeconds * 20, () => chest.Inventory["berries"] == 8);
        Require(world.Season == Season.Winter && bush.Remaining == 0 && chest.Inventory["berries"] == 8,
            $"the worker should find, pick and deliver the berries still on the winter bush. The worker says {worker.Status}");
    }

    private static void CheckWinterSavesKeepDamageAndCleanupWork(GameData data) {
        var (world, _, growing) = FarmBesideCompost(data);
        var spoiled = world.Add(ThingKind.Farm, growing.Pos + new Vector2(6, 0));
        DamageRipeWheat(world, spoiled);
        spoiled.Progress = 17;
        StockNextSowing(world, growing);
        SafeTick(world, 1);
        // A save made before the winter rules can have a live crop in winter.
        SkipClock(world, 90 * data.DaySeconds - world.Time + data.HourSeconds);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Season == Season.Winter && loaded.Find(growing.Id)?.FarmStage == FarmStage.Dead,
            "a living crop from an older winter save should be dead when play resumes");
        Require(loaded.Find(spoiled.Id) is { FarmStage: FarmStage.Spoiled, Progress: 17 },
            "a winter save should keep a crop's existing damage and the work already spent clearing it");
    }
}
