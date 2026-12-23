using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static CabinSteps;
using static Checks;
using static FarmSteps;
using static PlayerSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

public static class FarmChecks {
    public static void Run(GameData data) {
        IrrigationChecks.Run(data);
        Test(CheckDamagedCropSurvivesLoadAndBlocksSowing, data);
        Test(CheckFarmWorkersSpreadOutToWork, data);
        Test(CheckWorkersClearDamageCompostWasteAndSowAgain, data);
        Test(CheckCleanupWaitsForRoomAndDoesNotLoseWaste, data);
        Test(CheckHarvestWaitsWhenWasteLeavesTooFewOutputSlots, data);
        Test(CheckFarmPlotBuildsBesidePileAndTakesOnlyFarmGoods, data);
        Test(CheckDryWheatWaitsForWater, data);
        Test(CheckSpareSeedCannotTakeTheWaterSlot, data);
        Test(CheckSownWheatGrowsToRipeInItsDays, data);
        Test(CheckPlotHarvestedAloneKeepsSeedInItsOutput, data);
        Test(CheckRipeWheatKeepsStoredWater, data);
        Test(CheckTheLastLiterRipensWheatAtServerTickRate, data);
        Test(CheckWorkerFinishesHarvestHaulsCropAndSowsAgain, data);
        Test(CheckPlotHoldsTenLitersAndKeepsWaterOnLoad, data);
        Test(CheckHaulerPoursABucketAtFourCorners, data);
        Test(CheckWateredGrowthAllocatesNothing, data);
        Test(CheckAHeldPourWatersAPlotUntilItIsFull, data);
        Test(CheckABucketOfWaterLeavesARipePlotToHarvest, data);
    }

    private static void CheckDamagedCropSurvivesLoadAndBlocksSowing(GameData data) {
        foreach (var (before, damage) in new[] { (FarmStage.Growing, FarmStage.Dead), (FarmStage.Ripe, FarmStage.Dead),
            (FarmStage.Ripe, FarmStage.Spoiled), (FarmStage.Growing, FarmStage.Uprooted), (FarmStage.Ripe, FarmStage.Uprooted) }) {
            var (world, _, farm) = FarmBesideCompost(data);
            Require(!world.Farms.Damage(farm, damage), "bare soil should have no crop to damage");
            farm.FarmStage = before;
            farm.Progress = 15;
            StockNextSowing(world, farm);
            Require(world.Farms.Damage(farm, damage), $"{before} wheat should become {damage}");
            Require(!world.Farms.Damage(farm, damage) && farm.Progress == 0, "damage should replace the work on the crop once");
            var saved = world.Serialize();
            farm.FarmStage = FarmStage.Fallow;
            world.Deserialize(saved);
            var loaded = world.Find(farm.Id)!;
            SafeTick(world, 1);
            Require(loaded.FarmStage == damage && world.Farms.CropLook(loaded) > 4 && world.GatherBlock(loaded) != null,
                "the loaded plot should keep visible damage and refuse a harvest");
            Require(loaded.Inventory["wheat_seeds"] == 1 && loaded.Inventory["fertilizer"] == 1 && loaded.Output!.Count == 0,
                "damage should leave the next sowing in stock and make no harvest");
        }
    }

    private static void CheckWorkersClearDamageCompostWasteAndSowAgain(GameData data) {
        var (world, compost, farm) = FarmBesideCompost(data);
        DamageRipeWheat(world, farm);
        StockNextSowing(world, farm);
        Give(world, Inventory.Coins, 25);
        var worker = AddWorker(world, farm.Pos);
        world.SetDuty(worker, farm, JobKind.Farm, true);
        world.SetDuty(worker, farm, JobKind.Haul, true);
        Work(world, 2 * data.DaySeconds, () => compost.Inventory["fertilizer"] == 1);
        Require(farm.FarmStage == FarmStage.Growing && farm.Inventory["wheat_seeds"] == 0 && farm.Inventory["fertilizer"] == 0,
            "the plot should sow the stock on hand once cleared");
        Require(farm.Output!.Count == 0 && compost.Inventory["fertilizer"] == 1 && compost.Inventory["organic_waste"] == 0,
            "a hauler should bring all the Organic waste to compost, where it turns into fertilizer");
        Require(farm.Rounds == 0, "a cleanup should never count as a harvest");
    }

    private static void CheckFarmWorkersSpreadOutToWork(GameData data) {
        foreach (FarmStage stage in new[] { FarmStage.Ripe, FarmStage.Uprooted }) {
            var (world, _, farm) = FarmBesideCompost(data);
            farm.FarmStage = stage;
            var first = AddWorker(world, farm.Pos + Vector2.Down * 3.8f);
            var second = AddWorker(world, first.Pos + Vector2.Right);
            var third = AddWorker(world, first.Pos + Vector2.Left);
            Worker[] crew = [first, second, third];
            foreach (var worker in crew) world.SetDuty(worker, farm, JobKind.Farm, true);
            SafeTick(world, 8, until: () => crew.All(worker => worker.WorkState == WorkerWorkState.Gathering));
            Require(crew.All(worker => worker.WorkState == WorkerWorkState.Gathering), $"the whole crew should be working on {stage} wheat");
            for (int i = 0; i < crew.Length; i++) {
                var at = crew[i].Pos - farm.Pos;
                Require(at.Abs().X < 2.8f && at.Abs().Y < 2.8f && at.Length() > .55f, $"worker {i} should work inside an off-centre part of the plot, at {at}");
                for (int j = 0; j < i; j++) Require(crew[i].Pos.DistanceTo(crew[j].Pos) > .85f, "the crew should work separate parts of the same plot");
            }
            Require(farm.Progress > 0, "workers in different spots should still contribute to the plot's shared work");
        }
    }

    private static void CheckCleanupWaitsForRoomAndDoesNotLoseWaste(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        world.QuietNights = true; // Keep rats out while the old harvest waits during cleanup.
        DamageRipeWheat(world, farm);
        farm.Output!.Add("wheat", 4); farm.Output.Add("wheat_seeds", 2); farm.Output.Add("grass", 1);
        Give(world, Inventory.Coins, 25);
        var worker = AddWorker(world, farm.Pos);
        world.SetDuty(worker, farm, JobKind.Farm, true);
        Work(world, 2 * data.DaySeconds, () => worker.Status == "Cleanup waiting for room on the plot");
        Require(farm.FarmStage == FarmStage.Spoiled && farm.Output["organic_waste"] == 0,
            "the plot should keep its remains when Organic waste cannot fit");
        float worked = farm.Progress;
        Require(worked >= world.Farms.HarvestSeconds, "the worker should have finished the work and be waiting for room");
        var saved = world.Serialize();
        farm.Progress = 0;
        world.Deserialize(saved);
        farm = world.Find(farm.Id)!;
        Require(farm.Progress == worked, "loading should restore the completed cleanup progress");
        Require(world.Transfer(farm.Output!, world.Backpack, "grass", 1) == 1, "taking grass should make room for Organic waste");
        Work(world, data.DaySeconds, () => farm.FarmStage == FarmStage.Fallow);
        Require(farm.FarmStage == FarmStage.Fallow && farm.Output!["organic_waste"] == 4 && farm.Output["wheat"] == 4 && farm.Output["wheat_seeds"] == 2,
            "completed cleanup should resume after loading and make one full batch of Organic waste without replacing any harvest");
    }

    private static void CheckHarvestWaitsWhenWasteLeavesTooFewOutputSlots(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        farm.FarmStage = FarmStage.Ripe;
        farm.Output!.Add("organic_waste", 4);
        world.Player = farm.Pos;
        world.Gather(farm, world.Farms.HarvestSeconds);
        Require(farm.FarmStage == FarmStage.Ripe && farm.Output.Count == 4,
            "a harvest should wait until all three goods fit at the same time");
        Require(world.Transfer(farm.Output, world.Backpack, "organic_waste", 4) == 4, "the player should be able to take the waste from the plot");
        world.Gather(farm, 1);
        Require(farm.FarmStage == FarmStage.Fallow && farm.Output["wheat"] == 4 && farm.Output["wheat_seeds"] == 2 && farm.Output["grass"] == 1,
            "the entire harvest should go into the freed output");
    }

    private static void CheckABucketOfWaterLeavesARipePlotToHarvest(GameData data) {
        var world = EmptyWorld(data);
        var farm = world.Add(ThingKind.Farm, new Vector2(20, 20));
        farm.FarmStage = FarmStage.Ripe;
        world.Player = farm.Pos + Vector2.Down * 2.2f;
        HoldBucket(world, Water.Liquid, 10);
        Require(world.Farms.WaterRoom(farm) > 0 && !world.BucketPours.Waters(farm), "a ripe plot, which shows no water slot, should be harvested rather than watered");
    }

    private static void CheckAHeldPourWatersAPlotUntilItIsFull(GameData data) {
        var world = EmptyWorld(data);
        var farm = world.Add(ThingKind.Farm, new Vector2(20, 20));
        farm.FarmStage = FarmStage.Growing;
        world.Player = farm.Pos + Vector2.Down * 2.2f;
        string bottle = GiveVessel(world, Water.Empty, Water.Liquid, 3);
        Require(world.Transfer(world.Backpack, farm.Inventory, bottle, 1) == 1, "a bottle should pour into the plot's water slot");
        int room = world.Farms.WaterRoom(farm);
        string bucket = HoldBucket(world, Water.Liquid, 10);
        Require(room is > 0 and < 10 && world.BucketPours.Begin(farm.Id, farm.Pos, 1), "a bucket of water should start watering a plot in reach with room for less than a bucket");
        world.Tick(.5f * room + .1f);
        Require(world.Farms.WaterRoom(farm) == 0 && Vessels.LitersIn(world.Backpack, bucket) == 10 - room, "the plot should take a liter each half second until it is full");
        world.Tick(1);
        Require(world.Me.PourAttempt == 0 && Vessels.LitersIn(world.Backpack, bucket) == 10 - room, "a full plot should end the pour and the bucket keep the rest");
    }

    private static void CheckFarmPlotBuildsBesidePileAndTakesOnlyFarmGoods(GameData data) {
        var (world, compost, farm) = FarmBesideCompost(data);
        Require(farm.Pos == compost.Pos + new Vector2(4.5f, 1.5f), "a farm plot should snap edge to edge with a pile");
        Require(world.CanStand(farm.Pos), "a plot should be walkable");
        var next = world.Construction.Snap(ThingKind.Farm, farm.Pos + new Vector2(6.3f, .2f));
        Require(next == farm.Pos + new Vector2(6, 0), "farm plots six meters wide should snap edge to edge");
        world.Player = farm.Pos;
        Require(world.Construction.PlacementBlock(ThingKind.Chest, farm.Pos + new Vector2(2.8f, 2.8f)) == "Leave room around resources and buildings.",
            "a building should not fit inside a farm's corner");
        Require(!world.Holds(farm, "stone"), "a plot should take only farm goods");
        Require(world.GatherBlock(farm) != null, "a plot should have nothing to harvest before sowing");
    }

    private static void CheckDryWheatWaitsForWater(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        world.Transfer(world.Backpack, farm.Inventory, "wheat_seeds", 1);
        world.Transfer(world.Backpack, farm.Inventory, "fertilizer", 1);
        SafeTick(world, data.DaySeconds);
        Require(farm.FarmStage == FarmStage.Growing && farm.Progress == 0, "a dry plot sows but makes no progress");
    }

    private static void CheckSpareSeedCannotTakeTheWaterSlot(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        farm.FarmStage = FarmStage.Growing;
        farm.Inventory.Add("wheat_seeds", 63);
        farm.Inventory.Add("fertilizer", 1);
        farm.Output!.Add("wheat_seeds", 2);
        var worker = AddWorker(world, farm.Pos + new Vector2(0, 5));
        world.SetDuty(worker, farm, JobKind.Haul, true);
        Work(world, .25f, () => worker.Status.StartsWith("Sowing back "));
        Require(worker.Status.StartsWith("Sowing back "), "the hauler should be on the way to move the spare seed");
        world.Transfer(world.Backpack, farm.Inventory, "wheat_seeds", 1);
        Work(world, 8);
        string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 10);
        Require(farm.Inventory["wheat_seeds"] == 64 && world.Transfer(world.Backpack, farm.Inventory, bucket, 1) == 1,
            "a seed stack filled while the hauler walks must still leave a slot for water");
    }

    private static void CheckSownWheatGrowsToRipeInItsDays(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        world.Transfer(world.Backpack, farm.Inventory, "wheat_seeds", 1); world.Transfer(world.Backpack, farm.Inventory, "fertilizer", 1);
        world.Tick(.1f);
        Require(farm.FarmStage == FarmStage.Growing, "seeds and fertilizer should sow the plot");
        Require(farm.Inventory.Count == 0, "sowing should use up the seeds and fertilizer");
        Require(world.Farms.CropLook(farm) == 1, "a sown plot should show soil");
        var looks = new List<int>();
        for (int day = 0; day < 3; day++) {
            string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 10);
            Require(world.Transfer(world.Backpack, farm.Inventory, bucket, 1) == 1,
                $"a plot takes a full bucket on day {day + 1}: {Vessels.Count(world.Backpack, Bucket.Item, Water.Liquid, 10)} buckets held, {world.Farms.WaterLevel(farm):0.###} L left, in reach: {world.Reaches(farm)}");
            Work(world, data.DaySeconds - 1);
            looks.Add(world.Farms.CropLook(farm));
            Work(world, 1);
            Require(farm.Inventory[Water.Liquid] == 0 && world.Farms.WaterLevel(farm) == 0, "one day of growth consumes ten liters");
        }
        Require(looks.SequenceEqual(new[] { 1, 2, 3 }),
            $"wheat should grow through soil, straws and green plants: {string.Join(",", looks)}");
        Require(farm.FarmStage == FarmStage.Ripe, $"wheat should be ripe in {data.Farm.GrowDays} days");
        Require(world.Farms.CropLook(farm) == 4, "ripe wheat should look ripe");
    }

    /// <summary>A plot harvested with nobody to haul keeps its seed in the output: nothing sows it back on its own.</summary>
    private static void CheckPlotHarvestedAloneKeepsSeedInItsOutput(GameData data) {
        var world = EmptyWorld(data);
        var lone = world.Add(ThingKind.Farm, new Vector2(20, 14));
        lone.FarmStage = FarmStage.Ripe; world.Player = lone.Pos;
        world.Gather(lone, world.Farms.HarvestSeconds); world.Tick(1);
        Require(lone.FarmStage == FarmStage.Fallow, "a harvested plot should lie fallow");
        Require(lone.Output!["wheat_seeds"] == 2, "harvested seed should wait in the output");
        Require(lone.Inventory["wheat_seeds"] == 0, "harvested seed should not go into the plot by itself");
    }

    private static void CheckRipeWheatKeepsStoredWater(GameData data) {
        var world = EmptyWorld(data);
        world.QuietNights = true; // Keep rats out while the ripe wheat waits overnight.
        var farm = world.Add(ThingKind.Farm, new Vector2(20, 14));
        farm.FarmStage = FarmStage.Ripe;
        farm.Inventory.Add(Water.Liquid, 4);
        Work(world, data.DaySeconds);
        Require(farm.FarmStage == FarmStage.Ripe && world.Farms.WaterLevel(farm) == 4,
            "ripe wheat should keep its water for the next crop");
    }

    private static void CheckTheLastLiterRipensWheatAtServerTickRate(GameData data) {
        var world = EmptyWorld(data);
        var farm = world.Add(ThingKind.Farm, new Vector2(20, 14));
        float lastLiter = data.DaySeconds / 10;
        farm.FarmStage = FarmStage.Growing;
        farm.Progress = world.Farms.GrowSeconds - lastLiter;
        farm.Inventory.Add(Water.Liquid, 1);
        for (int tick = 0; tick < lastLiter * 30 + 2; tick++) world.Tick(1f / 30);
        Require(farm.FarmStage == FarmStage.Ripe && world.Farms.Dry(farm),
            "the last liter must ripen wheat at 30 ticks a second");
    }

    private static void CheckWorkerFinishesHarvestHaulsCropAndSowsAgain(GameData data) {
        var (world, compost, farm) = FarmBesideCompost(data);
        farm.FarmStage = FarmStage.Ripe;
        var origin = compost.Pos;
        world.Player = farm.Pos;
        world.Gather(farm, world.Farms.HarvestSeconds / 2);
        Require(farm.FarmStage == FarmStage.Ripe && Math.Abs(farm.Progress - world.Farms.HarvestSeconds / 2) < .01f, "the player should harvest by hand, without a tool");
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, origin + new Vector2(3, 4)));
        var worker = AddWorker(world, chest.Pos);
        world.Assign(worker, farm);
        Give(world, Inventory.Coins, 500);
        // The player waits out the nights in a cabin, out of the wolves' reach.
        var hut = world.Add(ThingKind.Hut, new Vector2(40, 40));
        StepInside(world, hut);
        for (int i = 0; i < 4 * data.DaySeconds && farm.FarmStage == FarmStage.Ripe; i++) SafeTick(world, 1);
        Require(farm.FarmStage == FarmStage.Fallow && farm.Output!["wheat_seeds"] + farm.Inventory["wheat_seeds"] == 2, "a worker should finish the shared harvest into the plot");
        SafeTick(world, 30);
        Require(farm.Inventory["wheat_seeds"] == 1 && chest.Inventory["wheat_seeds"] == 1,
                "the hauler should move one sowing's seeds from the output into the plot and carry the rest to storage");
        Require(chest.Inventory["wheat"] == 4, "the wheat should go to storage");
        Require(compost.Inventory["wheat"] == 0, "the wheat should not rot in the compost");
        Require(compost.Inventory["grass"] == 1, "the grass should go to the compost");
        chest.Inventory.Add("fertilizer", 1);
        SafeTick(world, 60);
        Require(farm.FarmStage == FarmStage.Growing, "the worker should sow again");
        Require(chest.Inventory["fertilizer"] == 0, "the worker should bring the fertilizer");
        Require(farm.Inventory["wheat_seeds"] == 1 && chest.Inventory["wheat_seeds"] == 0, "the worker should use the seeds moved back in and bring the spare seed for the next sowing");
    }

    private static void CheckPlotHoldsTenLitersAndKeepsWaterOnLoad(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        string first = GiveVessel(world, Bucket.Item, Water.Liquid, 10), second = GiveVessel(world, Bucket.Item, Water.Liquid, 10);
        Require(world.Transfer(world.Backpack, farm.Inventory, first, 1) + world.Transfer(world.Backpack, farm.Inventory, second, 1) == 1, "only one full bucket fits in the plot");
        Require(Vessels.Count(world.Backpack, Bucket.Item, Water.Liquid, 10) == 1 && world.Backpack[Bucket.Item] == 1, "the other bucket stays full");
        Work(world, data.DaySeconds / 2);
        Require(farm.Inventory[Water.Liquid] == 10, "a fallow plot does not use water");

        world.Transfer(world.Backpack, farm.Inventory, "wheat_seeds", 1);
        world.Transfer(world.Backpack, farm.Inventory, "fertilizer", 1);
        SafeTick(world, 42);
        Require(Math.Abs(world.Farms.WaterLevel(farm) - 9.5f) < .001f, "the first half liter should have gone into growth");
        Require(world.Transfer(world.Backpack, farm.Inventory, second, 1) == 0, "the fractional liter still counts toward capacity");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var restored = loaded.Find(farm.Id)!;
        Require(Math.Abs(loaded.Farms.WaterLevel(restored) - 9.5f) < .001f, "the fractional liter survives a load");
        Work(loaded, data.DaySeconds / 2 - 42);
        Require(Math.Abs(loaded.Farms.Growth(restored) - data.DaySeconds / 2) < .01f && restored.Inventory[Water.Liquid] == 5,
            "a half day of growth consumes five liters");
        Require(loaded.Transfer(loaded.Backpack, restored.Inventory, second, 1) == 1
            && Vessels.Count(loaded.Backpack, Bucket.Item, Water.Liquid, 5) == 1 && restored.Inventory[Water.Liquid] == 10,
            "a partial refill should leave the other five liters in the bucket");
    }

    private static void CheckHaulerPoursABucketAtFourCorners(GameData data) {
        foreach (int liters in new[] { 0, 1 }) {
            var (world, farm, source, worker) = FarmWithBucketHauler(data, liters);
            var stops = new HashSet<Vector2>();
            bool walked = false;
            for (int i = 0; i < 700 && !(stops.Count == 4 && worker.Tool == Bucket.Item); i++) {
                SafeTick(world, .05f);
                if (worker.WaterAction == WorkerWaterAction.Pour && worker.WaterTarget == farm.Id) stops.Add(worker.Pos);
                walked |= worker.WaterAction == WorkerWaterAction.WalkFarm;
            }
            Require(stops.Count == 4 && walked, $"a farm hauler should walk between four pouring spots (saw {stops.Count})");
            Require(stops.All(at => Math.Abs(at.X - 20) is > 1 and < 3 && Math.Abs(at.Y - 20) is > 1 and < 3),
                "the stops should sit inside the four corners of the plot");
            Require(world.Farms.WaterLevel(farm) is > 9.8f and <= 10 && worker.Tool == Bucket.Item && source.Inventory[Water.Liquid] == 40 + liters,
                "the hauler should pour ten liters from one bucket and keep the empty bucket");
        }
    }
    private static void CheckWateredGrowthAllocatesNothing(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        farm.FarmStage = FarmStage.Growing;
        farm.Inventory.Add(Water.Liquid, 10);
        AllocationChecks.Check("tick: watered farm plot", () => { world.Tick(1 / 60f); Fed(world); });
        Require(world.Farms.Growth(farm) > 10, "the measured ticks should advance growth");
    }
}
