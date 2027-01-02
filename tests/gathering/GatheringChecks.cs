using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static PlayerSteps;
using static WorkerSteps;
using static GatheringSteps;

/// <summary>Checks of gathering: the player's and a worker's gathering of trees, ore, leaves, berries and loose pieces, digging up stumps and bushes, and where a gatherer's load goes.</summary>
public static class GatheringChecks {
    public static void Run(GameData data) {
        Test(CheckGuestCanMoveAndRemoveAnOrderAfterItFindsItsFirstSpot, data);
        Test(CheckResourceOrdersWaitForKnownSpotsAndSurviveSave, data);
        Test(CheckWaterOrderWorksFromEitherShore, data);
        Test(CheckGathererHoldsALoadNothingTakesAndDoesJobsThatNeedNoHands, data);
        Test(CheckWorkerCutsWoodUntilTwelveAreInHand, data);
        Test(CheckWoodcutterFellsATreeAndSplitsBothItsLogs, data);
        Test(CheckWoodcutterResumesCuttingWhenGroundClears, data);
        Test(CheckWoodcutterKeepsTheExistingJobForTheSecondLog, data);
        Test(CheckGathererGoesOnToTheNextSpotUntilTheirHandsAreFull, data);
        Test(CheckCarriedGoodsGoToTheNearestOfAStationAndFilteredStorage, data);
        Test(CheckFuelGoesStraightIntoAFuelSlotThatBurnsIt, data);
        Test(CheckWorkerGathersWoodAndRetargetsWhenFilterChanges, data);
        Test(CheckToolsGateMiningAndFelling, data);
        Test(CheckSteelPickaxeYieldsFullStone, data);
        Test(CheckPickaxeHitsSometimesChipRock, data);
        Test(CheckLoosePiecesNeedNoToolOrGatherTime, data);
        Test(CheckValleyHasLooseStonesAndSticksToPickUp, data);
        Test(CheckRakeClearsLeavesWhichFallAgain, data);
        Test(CheckBerryBushesStartAlikeAndRegrowWhateverIsPicked, data);
        Test(CheckTinNeedsAPickaxe, data);
        Test(CheckWorkerStateFollowsGatheringAndReassignment, data);
        Test(CheckWorkerGoesToNextKnownTreeThenWaitsUntilOneIsSeen, data);
        Test(CheckPickerGoesToNextKnownLooseCoalThenWaits, data);
        Test(CheckMinerWorksDepositsBeforePickingUpChips, data);
        Test(CheckGathererWithoutAToolPicksUpLoosePieces, data);
        Test(CheckFelledTreeLeavesAStumpThatNeedsAShovel, data);
        Test(CheckFelledTreeFallsAwayFromWhoeverLandedTheLastBlow, data);
        Test(CheckShovelDigsUpAStumpForThreeWood, data);
        Test(CheckShovelDigsUpABushForThreeLeafSpots, data);
        Test(CheckDiggingWaitsForRoomInTheBackpack, data);
        Test(CheckBuildingOverStumpsAndBushesClearsThem, data);
        Test(CheckNewValleyGrowsBushesOnOpenGround, data);
        Test(CheckWoodcutterDigsUpStumpsWhileAShovelHangs, data);
        Test(CheckWoodcutterDigsTheirStumpBeforeANearerTree, data);
        Test(CheckWoodcutterWithoutAShovelGoesOnChopping, data);
        Test(CheckBushDiggerGoesToTheNextBushNotToLeaves, data);
        Test(CheckLeafRakerLeavesBushesAlone, data);
        Test(CheckBottlesRefillFromWaterAndCanBeDrunkDirectly, data);
        Test(CheckGuestCutsAFelledLogIntoTheirOwnBackpack, data);
    }

    /// <summary>Two resource orders wait independently for known spots, even if neither had a spot when saved.</summary>
    private static void CheckResourceOrdersWaitForKnownSpotsAndSurviveSave(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn;
        var bush = world.Add(ThingKind.Berries, at + Vector2.Right * 2, World.BushBerries);
        var leaves = world.Add(ThingKind.LeafSpot, at + Vector2.Down * 3, World.LeavesPerSpot);
        world.Player = at + Vector2.Down * 40;
        world.Look();
        var worker = AddWorker(world, at);
        world.GiveGatherOrder(worker, ThingKind.Berries);
        world.GiveGatherOrder(worker, ThingKind.LeafSpot);
        world.GiveGatherOrder(worker, ThingKind.Berries);
        Work(world, 1);
        Require(worker.Jobs.Count == 2 && !World.HasDuty(worker, bush.Id) && !World.HasDuty(worker, leaves.Id),
            "resource orders should not duplicate or send a worker to a spot no player has seen");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        worker = loaded.Workers.Single();
        Require(worker.Jobs.OfType<Duty>().Select(d => d.Kind).SequenceEqual(new ThingKind?[] { ThingKind.Berries, ThingKind.LeafSpot }),
            "loading should restore both waiting resource orders in the same order");
        loaded.Player = at;
        loaded.Look();
        loaded.Player = at + Vector2.Down * 40;
        Work(loaded, 2, () => World.HasDuty(worker, bush.Id) && World.HasDuty(worker, leaves.Id));
        Require(World.HasDuty(worker, bush.Id, JobKind.Gather) && World.HasDuty(worker, leaves.Id, JobKind.Gather),
            "each order should find its own resource once a player has seen it, even after the player walks away");
    }

    /// <summary>Moving or removing a waiting order still works if the host finds its first spot before the input arrives.</summary>
    private static void CheckGuestCanMoveAndRemoveAnOrderAfterItFindsItsFirstSpot(GameData data) {
        var (world, guest, _) = Hosted(data);
        var at = Terrain.Spawn;
        var bush = world.Add(ThingKind.Berries, at + Vector2.Right * 2, World.BushBerries);
        world.Player = guest.Pos = at + Vector2.Down * 40;
        world.Look();
        var worker = AddWorker(world, at);
        world.GiveGatherOrder(worker, ThingKind.Berries);
        var waiting = (Duty)worker.Jobs.Single();
        world.GiveGatherOrder(worker, ThingKind.LeafSpot);
        var move = new Command(Verb.MoveJob, 0, worker.Id, World.JobKey(waiting), -1, new Vector2(2, -1));
        var remove = new Command(Verb.Duty, waiting.Thing, worker.Id, "gather", 0, default);
        world.Player = at;
        world.Look();
        Work(world, 2, () => World.HasDuty(worker, bush.Id));
        Require(World.HasDuty(worker, bush.Id, JobKind.Gather), "the order should start at the bush before the click arrives");
        world.Run(guest, move);
        Require(worker.Jobs[1] == waiting, "a guest's drag should still move the order after it finds a bush");
        world.Run(guest, remove);
        Require(worker.Jobs is [Duty { Kind: ThingKind.LeafSpot }],
            "a guest's remove click should take away the berry order, leaving the separate leaf order");
    }

    /// <summary>Seeing the near shore is enough to send a water collector, even with the map's water point out of sight.</summary>
    private static void CheckWaterOrderWorksFromEitherShore(GameData data) {
        var world = EmptyWorld(data);
        var opposite = Terrain.WaterPoint(Terrain.Lake - Vector2.Right);
        var shore = Terrain.WaterPoint(Terrain.Lake + Vector2.Right);
        var water = world.Add(ThingKind.Water, opposite, 9999);
        world.Player = shore + Vector2.Right * 3;
        Require(!world.Sees(opposite), "the water's map point should be out of sight across the lake");
        world.Look();
        var store = TakeEverything(world, world.Add(ThingKind.Chest, shore + Vector2.Right * 2));
        store.Inventory.Add(Water.Empty, 1);
        var collector = AddWorker(world, store.Pos);
        world.GiveGatherOrder(collector, ThingKind.Water);
        Work(world, 30, () => Vessels.Count(store.Inventory, Water.Empty, Water.Liquid, Water.Capacity) == 1);
        Require(World.HasDuty(collector, water.Id, JobKind.Gather) &&
            Vessels.Count(store.Inventory, Water.Empty, Water.Liquid, Water.Capacity) == 1,
            $"the worker should bring a full bottle from the known shore to storage, but says '{collector.Status}'");
    }

    /// <summary>A steel axe splits Wood from a Log and the worker carries a full load to storage.</summary>
    private static void CheckWorkerCutsWoodUntilTwelveAreInHand(GameData data) {
        var world = EmptyWorld(data);
        var log = world.Add(ThingKind.Log, new Vector2(10, 10), 42);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(18, 10)));
        var cutter = Staff(world, log, JobKind.Gather);
        cutter.Tool = "steel_axe";
        Work(world, 2);
        Require(cutter.Bag["wood"] == 8, $"a woodcutter should hold 8 Wood after the first cutting cycle, found {cutter.Bag["wood"]}");
        Work(world, 1.75f);
        Require(cutter.Bag["wood"] == 12, $"a woodcutter should fill their hands on the second cycle, found {cutter.Bag["wood"]}");
        Work(world, 60, () => chest.Inventory["wood"] > 0);
        Require(chest.Inventory["wood"] == 12 && log.Remaining == 30, $"a woodcutter should carry 12 Wood at a time, stored {chest.Inventory["wood"]} and left {log.Remaining} on the Log");
    }

    private static void CheckGathererGoesOnToTheNextSpotUntilTheirHandsAreFull(GameData data) {
        var world = EmptyWorld(data);
        var first = world.Add(ThingKind.LooseCoal, new Vector2(10, 10), 1);
        world.Add(ThingKind.LooseCoal, new Vector2(12, 10), 1);
        world.Add(ThingKind.LooseCoal, new Vector2(14, 10), 1);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(18, 10)));
        world.Player = new Vector2(12, 12); world.Look();
        Staff(world, first, JobKind.Gather);
        Work(world, 60, () => chest.Inventory["coal"] > 0);
        Require(chest.Inventory["coal"] == 3, $"a picker should bring all three known pieces of coal in one load, not {chest.Inventory["coal"]}");
    }

    private static void CheckCarriedGoodsGoToTheNearestOfAStationAndFilteredStorage(GameData data) {
        var world = EmptyWorld(data);
        var log = world.Add(ThingKind.Log, new Vector2(10, 10), World.TreeWood);
        var near = Bench(world, new Vector2(12, 10), "wood_parts");
        var asking = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(20, 10)));
        asking.Inventory.Filter("wood", false, true);
        var open = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(11, 12)));
        var cutter = Staff(world, log, JobKind.Gather);
        cutter.Tool = "steel_axe";
        Work(world, 60, () => near.Inventory["wood"] > 0);
        Require(near.Inventory["wood"] == 12 && open.Inventory["wood"] == 0, "wood should go to the table that saws it before a nearer chest with no filter");
        near.Pos = new Vector2(40, 10);
        Work(world, 60, () => asking.Inventory["wood"] > 0);
        Require(asking.Inventory["wood"] == 12 && near.Inventory["wood"] == 12, "wood should go to a chest asking for it when that is nearer than the table");
    }

    private static void CheckFuelGoesStraightIntoAFuelSlotThatBurnsIt(GameData data) {
        var world = EmptyWorld(data);
        var log = world.Add(ThingKind.Log, new Vector2(10, 10), World.TreeWood);
        var furnace = world.Add(ThingKind.Furnace, new Vector2(13, 10));
        world.SetRecipe(furnace, "bread");
        TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(11, 12)));
        var cutter = Staff(world, log, JobKind.Gather);
        cutter.Tool = "steel_axe";
        Work(world, 60, () => furnace.Burner!["wood"] > 0);
        Require(furnace.Burner!["wood"] == 12, $"wood should go into the fuel slot of a furnace that burns it: the slot holds {furnace.Burner["wood"]}");
    }

    private static void CheckWorkerGathersWoodAndRetargetsWhenFilterChanges(GameData data) {
        var world = EmptyWorld(data);
        var tree = world.Add(ThingKind.Tree, new Vector2(10, 10), 5);
        var general = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(8.5f, 10)));
        var filtered = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(13, 10)));
        filtered.Inventory.Filter("wood", false, true);
        var worker = AddWorker(world, tree.Pos);
        worker.Tool = "steel_axe";
        world.Assign(worker, tree);

        Work(world, 12, () => worker.Bag["wood"] == 5);
        Require(worker.Bag["wood"] == 5 && world.Find(tree.Id) == null && world.ThingsOf(ThingKind.Log).Count == 0,
                "gathering worker should collect actual wood from its assigned resource");
        SafeTick(world, .1f);
        Require(worker.Destination == filtered.Id,
                "worker should route gathered wood to the explicitly accepting chest");

        // The worker already chose this destination and is walking with a load. A filter edit must
        // be applied before the eventual deposit, with the carrying bag kept intact during reroute.
        filtered.Inventory.InputFilter.Clear();
        filtered.Inventory.Filter("stone", false, true);
        SafeTick(world, .1f);
        Require(worker.Destination == general.Id && worker.Bag["wood"] == 5,
                "worker should retarget in transit when the destination filter changes");
        for (int i = 0; i < 32 && general.Inventory["wood"] == 0; i++) SafeTick(world, Step);
        Require(general.Inventory["wood"] == 5, "retargeted load should reach the newly accepting chest");
        Require(filtered.Inventory["wood"] == 0, "retargeted load should not leak into the old chest");
        Require(worker.Bag["wood"] == 0, "retargeted load should leave the worker's bag empty");
    }

    private static void CheckWoodcutterFellsATreeAndSplitsBothItsLogs(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn;
        var tree = world.Add(ThingKind.Tree, at + Vector2.Right * 3, 42);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, at + Vector2.Down * 4));
        var woodcutter = AddWorker(world, tree.Pos + Vector2.Down * 1.2f);
        woodcutter.Tool = "steel_axe";
        world.Assign(woodcutter, tree);
        Work(world, 200, () => chest.Inventory["wood"] == 42);
        Require(chest.Inventory["wood"] == 42 && world.Find(tree.Id) == null && world.ThingsOf(ThingKind.FallenTrunk).Count == 0
            && world.ThingsOf(ThingKind.Log).Count == 0 && world.Backpack["wood"] == 0,
            "one woodcutter should carry all 42 split Wood to storage after cutting both Logs from the trunk");
    }

    private static void CheckWoodcutterResumesCuttingWhenGroundClears(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn;
        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, at + Vector2.Right * 2, 42);
        HoldGather(world, tree, 18);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk).Single();
        var blocker = world.Add(ThingKind.Chest, trunk.Pos);
        var store = TakeEverything(world, world.Add(ThingKind.Chest, at + Vector2.Down * 4));
        var cutter = AddWorker(world, trunk.Pos + Vector2.Down);
        cutter.Tool = "steel_axe";
        world.SetDuty(cutter, trunk, JobKind.Gather, true);
        Work(world, 20, () => cutter.Status.Contains("clear ground", StringComparison.OrdinalIgnoreCase));
        Require(trunk.Progress == 2 && trunk.Remaining == 42 && World.HasDuty(cutter, trunk.Id, JobKind.Gather)
            && cutter.Status.Contains("clear ground", StringComparison.OrdinalIgnoreCase), "the woodcutter should keep their job while the final cut is blocked");
        world.Player = trunk.Pos + Vector2.Right;
        Require(world.Construction.Dismantle(blocker), "the player should be able to clear the obstruction");
        Work(world, 120, () => store.Inventory["wood"] == 42);
        Require(world.Find(trunk.Id) == null && store.Inventory["wood"] == 42, "the woodcutter should resume the same job and store all the Wood");
    }

    private static void CheckWoodcutterKeepsTheExistingJobForTheSecondLog(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn;
        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, at + Vector2.Right * 2, 42);
        HoldGather(world, tree, 18);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk).Single();
        HoldGather(world, trunk, 6);
        var logs = world.ThingsOf(ThingKind.Log);
        var first = logs[0];
        var second = logs[1];
        var nextTree = world.Add(ThingKind.Tree, at + Vector2.Down * 6, 42);
        TakeEverything(world, world.Add(ThingKind.Chest, at + Vector2.Down * 3));
        var cutter = AddWorker(world, first.Pos + Vector2.Down);
        cutter.Tool = "steel_axe";
        world.SetDuty(cutter, first, JobKind.Gather, true);
        world.SetDuty(cutter, nextTree, JobKind.Gather, true);
        world.SetDuty(cutter, second, JobKind.Gather, true);
        Work(world, 60, () => world.Find(first.Id) == null);
        Require(world.Find(first.Id) == null, "the worker should finish the first Log");
        Require(cutter.Jobs.OfType<Duty>().Select(duty => duty.Thing).SequenceEqual(new[] { nextTree.Id, second.Id }),
            "finishing the first Log should leave one job for the second Log in its original position");
        world.SetDuty(cutter, second, JobKind.Gather, false);
        Require(cutter.Jobs.OfType<Duty>().Single().Thing == nextTree.Id, "removing the second Log's job should keep the other job");
    }

    private static void CheckToolsGateMiningAndFelling(GameData data) {
        var world = EmptyWorld(data);
        var iron = world.Add(ThingKind.Iron, new Vector2(10, 10), 20);
        Achieve(world, "steel_pick");
        Require(world.GatherBlock(iron)?.Contains("pickaxe") == true,
                "the player must still carry a usable pickaxe to mine after previously forging one");
        Require(world.GatherBlock(iron, true) == null,
                "a worker's tools come from a tool station, so what the player carries does not block them");
        Give(world, "steel_pick", 1);
        Require(world.GatherBlock(iron) == null,
                "carrying a steel pickaxe should unlock player mining");
        Drop(world, "steel_pick", 1);
        Give(world, "steel_axe", 1);
        Require(world.GatherBlock(iron)?.Contains("pickaxe") == true && world.GatherBlock(world.Add(ThingKind.Tree, new Vector2(12, 12), 5)) == null,
                "an axe should fell trees but not mine ore");
        var boulder = world.Add(ThingKind.Stone, new Vector2(60, 20), 20);
        var at = world.Player;
        world.Player = boulder.Pos + new Vector2(1, 0);
        world.Gather(boulder, data.GatherSeconds * 3);
        Require(world.GatherBlock(boulder)?.Contains("pickaxe") == true && world.Backpack["stone"] == 0 && boulder.Remaining == 20,
                $"a boulder should give no stone by hand and ask for a pickaxe: {world.GatherBlock(boulder)}");
        world.Player = at;
    }

    private static void CheckSteelPickaxeYieldsFullStone(GameData data) {
        var world = EmptyWorld(data);
        var stone = world.Add(ThingKind.Stone, world.Player, 20);
        Give(world, "steel_pick", 1);

        world.Gather(stone, data.GatherSeconds / data.Items["steel_pick"].Speed);

        Require(world.Backpack["stone"] == 4,
                "a steel pickaxe should yield the full stone amount at its faster pace");
    }

    /// <summary>About one pickaxe hit in twenty on ore knocks a loose piece of it off nearby.</summary>
    private static void CheckPickaxeHitsSometimesChipRock(GameData data) {
        var world = EmptyWorld(data);
        var deposits = new[] { world.Add(ThingKind.Iron, new Vector2(20, 20), 600), world.Add(ThingKind.Iron, new Vector2(40, 20), 600) };
        Give(world, "steel_pick", 1);
        int hits = 0, gathered = 0;
        foreach (var deposit in deposits) {
            world.Player = deposit.Pos + new Vector2(1, 0);
            while (deposit.Remaining > 0) { world.Gather(deposit, data.GatherSeconds); hits++; gathered += Drop(world, "iron_ore"); }
        }
        var chips = world.Things.Where(t => t.Kind == ThingKind.IronChip).ToList();
        Require(gathered + chips.Count == 1200, $"ore gathered and chipped must add up to the two deposits' reserves: {gathered} gathered, {chips.Count} chipped");
        Require(chips.Count is >= 5 and <= 30, $"about one pickaxe hit in twenty should chip ore off: {chips.Count} of {hits}");
        Require(chips.All(c => deposits.Any(d => d.Pos.DistanceTo(c.Pos) <= GatherRules.ChipReach) && world.CanStand(c.Pos)), "a chip should land where it can be reached, within 2 tiles of its deposit");
        PickUp(world, chips[0]);
        Require(world.Backpack["iron_ore"] == 1, "a chip should give one ore");
    }

    private static void CheckLoosePiecesNeedNoToolOrGatherTime(GameData data) {
        var world = new World(data);
        var piece = world.Things.First(t => t.Kind == ThingKind.LooseCoal);
        Drop(world, "steel_axe");
        Require(world.GatherBlock(piece) == null, "loose coal should need no tool");
        PickUp(world, piece);
        Require(world.Backpack["coal"] == 2, "a loose coal piece should give coal");

        world = EmptyWorld(data);
        TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(12, 10)));
        var worker = AddWorker(world, new Vector2(10, 10));
        var assigned = world.Add(ThingKind.LooseCoal, new Vector2(10.5f, 10), 2);
        world.Assign(worker, assigned);
        SafeTick(world, Step);
        Require(world.Find(assigned.Id) == null && worker.Bag["coal"] == 2,
                "a worker should pick up a loose piece at once, and it should not linger as an empty pile");
    }

    /// <summary>Loose pieces need no tool and no gather time: the whole piece goes into the backpack, or a worker's bag at once.</summary>
    /// <summary>A new valley has loose stones and sticks on open ground, each picked up whole as one stone or one wood.</summary>
    private static void CheckValleyHasLooseStonesAndSticksToPickUp(GameData data) {
        var world = new World(data);
        var stones = world.Things.Where(t => t.Kind == ThingKind.LooseStone).ToList();
        var sticks = world.Things.Where(t => t.Kind == ThingKind.Stick).ToList();
        Require(stones.Count >= 20 && sticks.Count >= 10, $"the valley should have loose stones and sticks lying about: {stones.Count} stones, {sticks.Count} sticks");
        Require(stones.Concat(sticks).All(t => Terrain.Open(t.Pos)), "loose stones and sticks should lie on open ground");
        int stone = world.Backpack["stone"], wood = world.Backpack["wood"];
        PickUp(world, stones[0]); PickUp(world, sticks[0]);
        Require(world.Backpack["stone"] == stone + 1 && world.Backpack["wood"] == wood + 1, "a loose stone should give one stone and a stick one wood");
        Require(world.Find(stones[0].Id) == null && world.Find(sticks[0].Id) == null, "a picked-up stone or stick should be gone");
    }

    /// <summary>Leaves lie under oaks, come three times as fast with a rake as by hand, and fall again at dawn under live oaks.</summary>
    private static void CheckRakeClearsLeavesWhichFallAgain(GameData data) {
        var valley = new World(data) { Diary = { Quiet = true } };
        var oaks = valley.ThingsOf(ThingKind.Tree).Where(t => t.Id % World.TreeSpecies == 0 && !BadlandsTerrain.Contains(t.Pos))
            .Select(t => t.Pos + World.LeafOffset).ToHashSet();
        var spots = valley.ThingsOf(ThingKind.LeafSpot).Where(spot => !BadlandsTerrain.Contains(spot.Pos)).ToList();
        Require(spots.Count > oaks.Count * .8f && spots.All(spot => oaks.Contains(spot.Pos)), "oaks should drop leaf spots beside their trunks");
        var spot = spots[0];
        valley.Player = spot.Pos;
        Require(valley.GatherBlock(spot) == null, "leaves should be gathered by hand without a rake");
        valley.Gather(spot, data.GatherSeconds); valley.Gather(spot, data.GatherSeconds);
        Require(valley.Backpack["leaves"] == 0, "leaves by hand should take longer than two rake strokes");
        valley.Gather(spot, data.GatherSeconds);
        Require(valley.Backpack["leaves"] == 4, "leaves by hand should come in three times a rake stroke's time");
        Give(valley, "rake", 1);
        valley.Gather(spot, data.GatherSeconds);
        Require(valley.Backpack["leaves"] == 8, "a rake should gather leaves in one stroke's time");
        GatherUntil(valley, spot, "leaves", World.LeavesPerSpot);
        Require(spot.Remaining == 0 && valley.GatherBlock(spot) == "Raked clean. More leaves fall by tomorrow.",
            "an empty leaf spot under a live oak should promise fresh leaves");
        RunUntilDawn(valley);
        Require(spot.Remaining == World.LeavesPerSpot, "leaves should fall again at dawn under a live oak");

        var world = EmptyWorld(data);
        var workerSpot = world.Add(ThingKind.LeafSpot, new Vector2(10, 10), World.LeavesPerSpot);
        var station = TakeEverything(world, world.Add(ThingKind.Toolstation, new Vector2(14, 10)));
        station.Inventory.Add("rake", 1);
        TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(12, 12)));
        var worker = AddWorker(world, station.Pos);
        world.Assign(worker, workerSpot);
        world.Player = new Vector2(30, 30);
        SafeTick(world, 20, until: () => worker.Tool == "rake" && workerSpot.Remaining < World.LeavesPerSpot);
        Require(worker.Tool == "rake" && workerSpot.Remaining < World.LeavesPerSpot, "a worker should fetch the rake and rake leaves");
    }

    private static void CheckBerryBushesStartAlikeAndRegrowWhateverIsPicked(GameData data) {
        var world = new World(data);
        var bushes = world.Things.Where(t => t.Kind == ThingKind.Berries).ToList();
        Require(bushes.All(b => b.Remaining == 24), "every bush should start with 24 berries, as many as it regrows");
        var bush = bushes[0];
        world.Player = bush.Pos;
        float pickedAt = world.Time;
        world.Gather(bush, data.GatherSeconds);
        Require(bush.Remaining == 20, "one gather should pick 4 berries");
        RunUntil(world, pickedAt + 1);
        float regrows = bush.Regrow;
        Require(regrows >= pickedAt + data.BerryRegrowSeconds && regrows <= world.Time + data.BerryRegrowSeconds,
            "picking should start the bush's usual regrowth time");
        RunUntil(world, regrows - 2);
        Require(bush.Remaining <= 20 && bush.Regrow == regrows,
            "a bush should not fruit early or change its deadline if deer eat more berries");
        RunUntil(world, regrows + 1);
        Require(bush.Remaining == 24, "a bush picked only in part should be full again once its hours have passed");
    }

    /// <summary>Tin is mined with a pickaxe, from a cliff with two deposits and no loose pieces.</summary>
    private static void CheckTinNeedsAPickaxe(GameData data) {
        var world = EmptyWorld(data);
        var fresh = new World(data);
        var cliff = Cliff.Of(ThingKind.Tin);
        Require(fresh.Things.Count(t => t.Kind == ThingKind.Tin && cliff.DistanceTo(t.Pos) < 3) == 2,
                "the tin cliff should have two deposits and no loose pieces");
        var tin = world.Add(ThingKind.Tin, Site(0, 0), 400);
        world.Player = tin.Pos;
        Require(world.GatherBlock(tin)?.Contains("pickaxe") == true, "tin should need a pickaxe");
        Give(world, "steel_pick", 1);
        GatherUntil(world, tin, "tin_ore", 4);
        Require(world.Backpack["tin_ore"] == 4, "a pickaxe should mine tin ore");
    }

    private static void CheckWorkerStateFollowsGatheringAndReassignment(GameData data) {
        var world = EmptyWorld(data);
        var tree = world.Add(ThingKind.Tree, new Vector2(10, 10), 12);
        TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(12, 10)));
        var worker = AddWorker(world, tree.Pos);
        worker.Tool = "steel_axe";
        world.Assign(worker, tree);

        world.Tick(.25f);
        Require(worker.WorkState == WorkerWorkState.Gathering,
                "a worker at its resource should enter gathering state through World.Tick");

        world.Assign(worker, null);
        Require(worker.WorkState == WorkerWorkState.Idle,
                "reassigning a working worker to idle should clear its transient work state");
        world.Tick(.25f);
        Require(worker.WorkState == WorkerWorkState.Idle,
                "an available worker should remain idle after its next simulation tick");
    }

    private static void CheckWorkerGoesToNextKnownTreeThenWaitsUntilOneIsSeen(GameData data) {
        var (world, said, post) = KnownSpots(data);
        var at = Terrain.Spawn;
        var spent = world.Things.Single(t => t.Kind == ThingKind.Tree && t.Pos == at + new Vector2(1, 0));
        var seen = world.Things.Single(t => t.Kind == ThingKind.Tree && t.Pos == at + new Vector2(6, 0));
        var unseen = world.Things.Single(t => t.Kind == ThingKind.Tree && t.Pos == at + new Vector2(3, 0));
        var worker = AddWorker(world, spent.Pos);
        worker.Tool = "steel_axe";
        world.Assign(worker, spent);
        for (int i = 0; i < 600 && worker.Assignment != seen.Id; i++) world.Tick(.1f);
        Require(worker.Assignment == seen.Id, "a worker whose tree is felled should move to the nearest tree a player has seen");
        Require(worker.Jobs.Count == 1, "the worker should keep one duty");
        Require(((Duty)worker.Jobs[0]).Thing == seen.Id, "the worker's duty should be the seen tree");
        Require(unseen.Remaining == 5, "the worker should not go to a closer tree under black fog");
        Require(world.Remembered(seen.Id) != null && !world.Sees(seen.Pos), "the next tree should be one known from memory, now out of sight");

        for (int i = 0; i < 700 && (!worker.Status.Contains("waiting at the trading post", StringComparison.Ordinal)
            || worker.Pos.DistanceTo(post.Pos + Vector2.One) >= 1.5f); i++) world.Tick(.1f);
        Require(world.Find(seen.Id) == null && world.ThingsOf(ThingKind.Log).Count == 0, "the worker should finish the tree and its Log");
        Require(worker.Jobs.Count == 1, "the worker should keep the gathering order");
        Require(worker.Pos.DistanceTo(post.Pos + Vector2.One) < 1.5f,
            "a worker who knows no other tree should wait at the trading post");
        Require(said.Count(m => m.Contains("knows no other tree", StringComparison.Ordinal)) == 1, "a worker who knows no other tree should say so once");

        world.Player = at; world.Look();
        Work(world, 2, () => worker.Assignment == unseen.Id);
        Require(worker.Assignment == unseen.Id, "once a player sees another tree, the waiting worker should go to it");
    }

    private static void CheckPickerGoesToNextKnownLooseCoalThenWaits(GameData data) {
        var (world, _, post) = KnownSpots(data);
        var at = Terrain.Spawn;
        var coal = world.Things.Single(t => t.Kind == ThingKind.LooseCoal && t.Pos == at + new Vector2(0, 3));
        var moreCoal = world.Things.Single(t => t.Kind == ThingKind.LooseCoal && t.Pos == at + new Vector2(4, 4));
        var picker = AddWorker(world, coal.Pos);
        world.Assign(picker, coal);
        for (int i = 0; i < 20 && world.Find(coal.Id) != null; i++) world.Tick(.1f);
        Require(world.Find(coal.Id) == null && picker.Assignment == moreCoal.Id, "a worker who picks up the last of a loose coal should go to the next known one, not a closer one under black fog");
        for (int i = 0; i < 400 && (world.Find(moreCoal.Id) != null
            || picker.Pos.DistanceTo(post.Pos + Vector2.One) >= 1.5f); i++) world.Tick(.1f);
        Require(world.Find(moreCoal.Id) == null, "a worker who picked up the last known loose coal should have it gone");
        Require(picker.Jobs.Count == 1, "the worker should keep one duty");
        Require(((Duty)picker.Jobs[0]).Kind == ThingKind.LooseCoal, "the worker should keep the loose coal duty");
        Require(picker.Pos.DistanceTo(post.Pos + Vector2.One) < 1.5f, "the worker should wait at the trading post");
    }

    /// <summary>A miner moves on to the next known deposit of the same ore, and picks up its loose chips only once no deposit is left.</summary>
    private static void CheckMinerWorksDepositsBeforePickingUpChips(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, at + new Vector2(2, 2)));
        TakeEverything(world, world.Add(ThingKind.Toolstation, at + new Vector2(-2, 2))).Inventory.Add("steel_pick", 1);
        var near = world.Add(ThingKind.Iron, at + new Vector2(1, 0), 4);
        var chip = world.Add(ThingKind.IronChip, at + new Vector2(2, -1.5f), 1);
        var far = world.Add(ThingKind.Iron, at + new Vector2(6, 0), 4);
        world.Player = at; world.Look();
        var miner = AddWorker(world, near.Pos);
        world.Assign(miner, near);
        bool chipFirst = false;
        for (int i = 0; i < 1200 && world.Find(chip.Id) != null; i++) { world.Tick(.1f); chipFirst |= world.Find(chip.Id) == null && far.Remaining > 0; }
        Require(!chipFirst, "a miner should work the next known deposit before picking up chips");
        Require(far.Remaining == 0 && world.Find(chip.Id) == null, "a miner out of deposits should pick up the known chips");
        for (int i = 0; i < 300 && miner.Bag.Count > 0; i++) world.Tick(.1f);
        Require(chest.Inventory["iron_ore"] >= 9, $"the ore and the chip should end up in storage: {chest.Inventory["iron_ore"]}");
    }

    /// <summary>A miner with no pickaxe to be had picks up known loose ore instead of waiting at the deposit.</summary>
    private static void CheckGathererWithoutAToolPicksUpLoosePieces(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, at + new Vector2(2, 2)));
        var deposit = world.Add(ThingKind.Iron, at + new Vector2(1, 0), 40);
        var chip = world.Add(ThingKind.IronChip, at + new Vector2(-2, -1.5f), 1);
        world.Player = at; world.Look();
        var miner = AddWorker(world, deposit.Pos);
        world.Assign(miner, deposit);
        for (int i = 0; i < 300 && chest.Inventory["iron_ore"] == 0; i++) world.Tick(.1f);
        Require(world.Find(chip.Id) == null && chest.Inventory["iron_ore"] == 1 && deposit.Remaining == 40, "a miner without a pickaxe should pick up the loose ore and leave the deposit");
    }

    private static void CheckFelledTreeLeavesAStumpThatNeedsAShovel(GameData data) {
        var world = EmptyWorld(data);
        var tree = world.Add(ThingKind.Tree, new Vector2(10, 10), 4);
        Give(world, "steel_axe");
        HoldGather(world, tree, 10);
        var stump = world.Things.SingleOrDefault(t => t.Kind == ThingKind.Stump);
        Require(world.Find(tree.Id) == null && stump != null && stump.Pos == tree.Pos, "a felled tree should leave a stump where it stood");
        Require(stump.OfTree == tree.Id, "a stump should keep on record which tree left it, since that tree's size shapes it");
        Require(world.ThingsOf(ThingKind.FallenTrunk).Count == 1 && world.Backpack["wood"] == 0, "felling should leave the Wood in the fallen trunk");
        Require(world.GatherBlock(stump)?.Contains("shovel") == true, $"a stump should ask for a shovel: {world.GatherBlock(stump)}");
        HoldGather(world, stump, 10);
        Require(world.Find(stump.Id) != null && stump.Progress == 0 && world.Backpack["wood"] == 0, "a stump should stay in the ground untouched without a shovel");
    }

    private static void CheckFelledTreeFallsAwayFromWhoeverLandedTheLastBlow(GameData data) {
        var world = EmptyWorld(data);
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn, 4);
        Give(world, "steel_axe");
        HoldGather(world, tree, 10);
        var felled = world.Things.Single(t => t.Kind == ThingKind.Stump);
        // The player chops from the tree's east side, so it falls west.
        Require(Vector2.FromAngle(felled.FellToward).DistanceTo(Vector2.Left) < .01f, $"a tree the player fells from its east side should fall west: {Vector2.FromAngle(felled.FellToward)}");
        var lot = Woodlot(data);
        Vector2 cutter = Vector2.Zero;
        Work(lot.World, 300, () => { cutter = lot.Cutter.Pos; return lot.World.Things.Any(t => t.Kind == ThingKind.Stump); });
        var stump = lot.World.Things.Single(t => t.Kind == ThingKind.Stump);
        Require(Vector2.FromAngle(stump.FellToward).Dot((stump.Pos - cutter).Normalized()) > .999f, $"a tree a woodcutter fells should fall away from them: {Vector2.FromAngle(stump.FellToward)} from {cutter}");
    }

    private static void CheckShovelDigsUpAStumpForThreeWood(GameData data) {
        var world = EmptyWorld(data);
        var stump = world.Add(ThingKind.Stump, new Vector2(10, 10), World.StumpWood);
        Give(world, "steel_shovel");
        var heard = Listen(world);
        HoldGather(world, stump, 1);
        Require(world.Find(stump.Id) != null && stump.Progress > 0 && world.Backpack["wood"] == 0, "a stump should take more than a second of digging and give nothing until it is out");
        HoldGather(world, stump, 20);
        Require(world.Find(stump.Id) == null, "a shovel should dig a stump out of the ground for good");
        Require(world.Backpack["wood"] == 3, $"a dug up stump should give 3 wood: {world.Backpack["wood"]}");
        Require(heard.Contains("dig_up"), $"a stump coming out of the ground should be heard: {string.Join(",", heard)}");
    }

    private static void CheckShovelDigsUpABushForThreeLeafSpots(GameData data) {
        var world = EmptyWorld(data);
        var bush = world.Add(ThingKind.Bush, new Vector2(10, 10), World.BushLeaves);
        Require(world.GatherBlock(bush)?.Contains("shovel") == true, $"a bush should ask for a shovel: {world.GatherBlock(bush)}");
        HoldGather(world, bush, 10);
        Require(world.Find(bush.Id) != null && world.Backpack["leaves"] == 0, "a bush should stay in the ground without a shovel");
        Give(world, "steel_shovel");
        HoldGather(world, bush, 20);
        Require(world.Find(bush.Id) == null, "a shovel should dig a bush out of the ground for good");
        // An oak's patch holds 12 leaves.
        Require(world.Backpack["leaves"] == 36, $"a dug up bush should give 36 leaves, three leaf spots' worth: {world.Backpack["leaves"]}");
    }

    private static void CheckDiggingWaitsForRoomInTheBackpack(GameData data) {
        var world = EmptyWorld(data);
        var bush = world.Add(ThingKind.Bush, new Vector2(10, 10), World.BushLeaves);
        SetBackpackSlots(world, 1);
        Give(world, "steel_shovel");
        Require(world.GatherBlock(bush)?.Contains("room") == true, $"a full backpack should say it has no room for the leaves: {world.GatherBlock(bush)}");
        HoldGather(world, bush, 20);
        Require(world.Find(bush.Id) != null && bush.Remaining == 36 && bush.Progress == 0, "a bush should stay whole while the backpack has no room for all of it");
        SetBackpackSlots(world, 2);
        HoldGather(world, bush, 20);
        Require(world.Find(bush.Id) == null && world.Backpack["leaves"] == 36, "the bush should come out once there is room");
    }

    private static void CheckBuildingOverStumpsAndBushesClearsThem(GameData data) {
        var world = EmptyWorld(data);
        var at = new Vector2(20, 20);
        var stump = world.Add(ThingKind.Stump, at + new Vector2(.3f, 0), World.StumpWood);
        var bush = world.Add(ThingKind.Bush, at + new Vector2(-.4f, .2f), World.BushLeaves);
        var apart = world.Add(ThingKind.Bush, at + new Vector2(4, 0), World.BushLeaves);
        Give(world, data.Buildings[ThingKind.Chest].Cost);
        BuildAt(world, ThingKind.Chest, at);
        Require(world.Find(stump.Id) == null && world.Find(bush.Id) == null, "a building should go up over a stump and a bush and clear them away");
        Require(world.Find(apart.Id) != null, "a bush away from the building should stay");
        Require(world.Backpack["wood"] == 0 && world.Backpack["leaves"] == 0, "what a building clears away should give nothing");
    }

    private static void CheckNewValleyGrowsBushesOnOpenGround(GameData data) {
        var world = new World(data);
        var bushes = world.Things.Where(t => t.Kind == ThingKind.Bush).ToList();
        Require(bushes.Count > 200, $"a new valley should have a couple of hundred bushes: {bushes.Count}");
        Require(bushes.All(b => b.Remaining == 36), "every bush should hold 36 leaves");
        Require(bushes.All(b => world.CanStand(b.Pos) && b.Pos.DistanceTo(Terrain.Spawn) >= 6), "bushes should grow on open ground away from the clearing");
        var crowded = bushes.FirstOrDefault(b => world.Things.Any(t => t != b && t.Pos.DistanceTo(b.Pos) < .9f));
        Require(crowded == null, $"a bush should not grow into another thing: {crowded?.Pos}");
    }

    private static void CheckWoodcutterDigsUpStumpsWhileAShovelHangs(GameData data) {
        var lot = Woodlot(data);
        lot.Rack.Inventory.Add("steel_shovel", 1);
        Work(lot.World, 300, () => lot.Cutter.Assignment == lot.Next.Id);
        Require(lot.Cutter.Assignment == lot.Next.Id, $"the woodcutter should get to the next tree: {lot.Cutter.Status}");
        Require(lot.World.Things.All(t => t.Kind != ThingKind.Stump), "a woodcutter with a shovel to take should dig up the stump before the next tree");
        // The felled tree held 5 wood and its stump 3 more; the woodcutter tops their hands up to 12 at the next tree before storing.
        Work(lot.World, 60, () => lot.Chest.Inventory["wood"] > 0);
        Require(lot.Chest.Inventory["wood"] == 12 && lot.World.Find(lot.Next.Id) == null, $"the tree's 5 wood, its stump's 3 and 4 from the next tree should reach storage in one load: {lot.Chest.Inventory["wood"]}");
    }

    private static void CheckWoodcutterDigsTheirStumpBeforeANearerTree(GameData data) {
        var lot = Woodlot(data);
        lot.World.Find(lot.Cutter.Assignment)!.Remaining = World.TreeWood;
        lot.Rack.Inventory.Add("steel_shovel", 1);
        var logs = lot.World.ThingsOf(ThingKind.Log);
        Work(lot.World, 60, () => logs.Count > 0);
        Require(logs.Count == 2, "the woodcutter should cut the fallen trunk into two Logs");
        var last = logs[1];
        var stump = lot.World.ThingsOf(ThingKind.Stump).Single();
        var nearer = lot.World.Add(ThingKind.Tree, last.Pos + (last.Pos - stump.Pos).Normalized(), World.TreeWood);
        lot.World.Look();
        Work(lot.World, 120, () => lot.Cutter.Assignment == stump.Id);
        Require(logs.Count == 0 && lot.Cutter.Assignment == stump.Id && nearer.Progress == 0,
            "the woodcutter should split both Logs and take their shovel to the stump before starting a nearer tree");
    }

    private static void CheckWoodcutterWithoutAShovelGoesOnChopping(GameData data) {
        var lot = Woodlot(data);
        Work(lot.World, 300, () => lot.Next.Progress > 0);
        Require(lot.Next.Progress > 0, $"a woodcutter with no shovel to take should chop the next tree: {lot.Cutter.Status}");
        Require(lot.World.Things.Count(t => t.Kind == ThingKind.Stump) == 1, "the stump should stay in the ground without a shovel");
        Work(lot.World, 60, () => lot.Chest.Inventory["wood"] > 0);
        Require(lot.Chest.Inventory["wood"] == 12, $"only chopped wood should reach storage, 12 at a time: {lot.Chest.Inventory["wood"]}");
    }

    private static void CheckBushDiggerGoesToTheNextBushNotToLeaves(GameData data) {
        var (world, bush, leaves, chest, rack) = Thicket(data);
        var next = world.Add(ThingKind.Bush, bush.Pos + new Vector2(6, 0), World.BushLeaves);
        world.Look();
        rack.Inventory.Add("steel_shovel", 1);
        Hire(world, bush);
        Work(world, 300, () => chest.Inventory["leaves"] == 72);
        Require(world.Find(bush.Id) == null && world.Find(next.Id) == null, "a worker digging bushes should go on to the next bush");
        Require(chest.Inventory["leaves"] == 72, $"two bushes should bring 72 leaves to storage: {chest.Inventory["leaves"]}");
        Require(leaves.Remaining == 12, $"a worker digging bushes should leave the nearer leaf spot alone: {leaves.Remaining}");
    }

    private static void CheckLeafRakerLeavesBushesAlone(GameData data) {
        var (world, bush, leaves, chest, rack) = Thicket(data);
        rack.Inventory.Add("steel_shovel", 1);
        Hire(world, leaves);
        Work(world, 300, () => chest.Inventory["leaves"] == 12);
        Work(world, 60);
        Require(chest.Inventory["leaves"] == 12, $"a raker should bring the patch's 12 leaves to storage: {chest.Inventory["leaves"]}");
        Require(world.Find(bush.Id) != null && bush.Progress == 0, "a worker raking leaves should leave the bush beside the patch alone");
    }

    private static void CheckBottlesRefillFromWaterAndCanBeDrunkDirectly(GameData data) {
        var world = new World(data, false);
        var lake = new Thing { Kind = ThingKind.Water };
        SetBackpackSlots(world, 1);
        Give(world, "empty_bottle", 1);
        Require(Water.CollectWater(world, lake) == WaterCollectResult.RefilledBottle, "gathering with an empty bottle should refill it");
        Require(Vessels.Count(world.Backpack, Water.Empty, Water.Liquid, 3) == 1, "refilling should give one full bottle");
        Require(world.Backpack.Count == 1, "refilling should not create bottles");
        Require(world.Backpack.UsedSlots == 1, "refilling should reuse its slot");
        Require(Water.CollectWater(world, lake) == WaterCollectResult.NoChange, "a full bottle should not refill into an extra bottle");

        var priority = new World(data, false);
        GiveWater(priority, 1);
        Give(priority, "empty_bottle", 1);
        Water.CollectWater(priority, lake);
        Require(Vessels.Count(priority.Backpack, Water.Empty, Water.Liquid, 3) == 1, "an empty bottle should refill first");
        Require(Vessels.Count(priority.Backpack, Water.Empty, Water.Liquid, 1) == 1, "the partial bottle should stay partial");
        Require(priority.Backpack["empty_bottle"] == 0, "no empty bottle should remain after the refill");

        DropVessels(world, Water.Empty, Water.Liquid, Water.Capacity);
        SetNeeds(world, thirst: 25);
        Require(Water.CollectWater(world, lake) == WaterCollectResult.SourceLiter, "gathering without a bottle should drink directly from the source");
        Require(world.Thirst > 58.32f, "a direct source liter should restore at least one third thirst");
        Require(world.Thirst < 58.34f, "a direct source liter should restore no more than one third thirst");
        Require(world.Backpack.Count == 0, "a direct source liter should not create a bottle");
    }

    /// <summary>A guest can fell a tree, cut its trunk and split a Log into their own backpack.</summary>
    private static void CheckGuestCutsAFelledLogIntoTheirOwnBackpack(GameData data) {
        var (world, guest, _) = Hosted(data);
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(4, 0), 12);
        world.As(guest, () => world.MoveTo(tree.Pos + new Vector2(.8f, 0)));
        guest.GatherTarget = tree.Id;
        FedPlayersTick(world, data.GatherSeconds * 2 + .5f);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk).Single();
        Require(guest.Backpack["wood"] == 0 && world.ThingsOf(ThingKind.Log).Count == 0, "the guest felling a tree should leave a trunk in the shared world");
        UntilTreesLie(world);
        world.As(guest, () => world.MoveTo(trunk.Pos + new Vector2(.8f, 0)));
        guest.GatherTarget = trunk.Id;
        FedPlayersTick(world, data.GatherSeconds * 2 + .5f);
        var log = world.ThingsOf(ThingKind.Log).Single();
        Require(guest.Backpack["wood"] == 0 && world.Find(trunk.Id) == null, "the guest cutting the trunk should produce a grounded Log");
        world.As(guest, () => world.MoveTo(log.Pos + new Vector2(.8f, 0)));
        guest.GatherTarget = log.Id;
        FedPlayersTick(world, data.GatherSeconds * 2 + .5f);
        Require(guest.Backpack["wood"] == 12 && world.Backpack["wood"] == 0 && world.Find(log.Id) == null,
            "only the guest splitting the Log should get its Wood, and the Log should leave the shared world");
    }

    /// <summary>A gatherer only starts while storage takes the resource, so the load is left with no taker by the chest's filter changing on the way.</summary>
    private static void CheckGathererHoldsALoadNothingTakesAndDoesJobsThatNeedNoHands(GameData data) {
        var world = EmptyWorld(data);
        var leaves = world.Add(ThingKind.LeafSpot, new Vector2(10, 12), 12);
        world.Player = new Vector2(12, 10); world.Look();
        var bench = Bench(world, new Vector2(14, 10), "wood_parts", "steel_chisel");
        bench.Inventory.Add("wood", 4);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(16, 12)));
        chest.Inventory.Add("wood", 20);
        var worker = Staff(world, leaves, JobKind.Gather);
        world.SetDuty(worker, bench, JobKind.Haul, true); world.SetDuty(worker, bench, JobKind.Produce, true);
        Work(world, 30, () => worker.Bag["leaves"] > 0);
        // The chest now takes only wood in and lets only wood out, to a hauler, so it takes no leaves back either.
        world.SetFilter(chest, "wood", false, true); world.SetFilter(chest, "wood", true, true);
        Work(world, 90, () => bench.Rounds > 0);
        int held = worker.Bag["leaves"];
        Require(held > 0 && chest.Inventory["leaves"] == 0, $"a gatherer whose leaves nothing takes should hold them: {worker.Status}");
        Require(bench.Rounds > 0, $"a worker holding a load nothing takes should craft at the table: {worker.Status}");
        Require(chest.Inventory["wood"] == 20, "a worker holding a load should not haul wood to the table");
        world.SetFilter(chest, Inventory.Everything, false, true);
        Work(world, 30, () => worker.Bag.Count == 0);
        Require(chest.Inventory["leaves"] >= held, "once the chest takes everything, the worker should store the leaves there");
    }
}
