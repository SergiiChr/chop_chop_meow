using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static FarmSteps;
using static SetupSteps;
using static WorldSteps;

public static class WinterEffectsChecks {
    public static void Run(GameData data) {
        Test(CheckFirstWinterLeavesGrowingAndRipeCropsForNormalCleanup, data);
        Test(CheckBerryGatheringWaitsForSpring, data);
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

    private static void CheckBerryGatheringWaitsForSpring(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        var bush = world.Add(ThingKind.Berries, world.Player, 24);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, world.Player + new Vector2(3, 0)));
        var assigned = AddWorker(world, bush.Pos);
        var queued = AddWorker(world, chest.Pos);
        Give(world, Inventory.Coins, 40);
        world.SetDuty(assigned, bush, JobKind.Gather, true);

        SkipClock(world, 90 * data.DaySeconds - world.Time - 1);
        Require(world.ResourceStock(bush) == 24 && world.GatherBlock(bush) == null, "berries should remain available on autumn's last night");
        RunUntilDawn(world);
        world.GiveGatherOrder(queued, ThingKind.Berries);
        world.Gather(bush, data.GatherSeconds);
        Work(world, data.GatherSeconds * 3);
        Require(world.ResourceStock(bush) == 0 && world.Backpack["berries"] == 0 && chest.Inventory["berries"] == 0
            && assigned.Bag["berries"] == 0 && queued.Bag["berries"] == 0 && bush.Remaining == 24,
            "winter should hide the berries and stop the player and either gather order from taking any");
        Require(assigned.Status.Contains("winter") && queued.Status.Contains("winter"),
            "workers with a bush or a job still waiting for one should say why no berries can be gathered");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var loadedBush = loaded.Find(bush.Id)!;
        Require(loaded.Season == Season.Winter && loaded.ResourceStock(loadedBush) == 0 && loaded.GatherBlock(loadedBush)?.Contains("winter") == true,
            "reloading a winter settlement should still show a fruitless bush and explain why gathering is blocked");
        SkipClock(loaded, 120 * data.DaySeconds - loaded.Time - 1);
        RunUntilDawn(loaded);
        loaded.Gather(loadedBush, data.GatherSeconds);
        Require(loaded.Season == Season.Spring && loaded.Backpack["berries"] == 4 && loaded.ResourceStock(loadedBush) == 20,
            "the spring bush should again give a normal gather to the player");
        Work(loaded, data.GatherSeconds * 20, () => loaded.Find(chest.Id)!.Inventory["berries"] > 0);
        var springGatherer = loaded.Workers.Single(w => w.Id == queued.Id);
        Require(World.HasDuty(springGatherer, bush.Id, JobKind.Gather),
            $"the queued order should discover the spring bush. The worker says {springGatherer.Status}, with {loadedBush.Remaining} berries still on the bush");
        Require(loaded.Find(chest.Id)!.Inventory["berries"] > 0,
            $"the worker should deliver spring berries. The crew says {springGatherer.Status} and {loaded.Workers.Single(w => w.Id == assigned.Id).Status}");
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
