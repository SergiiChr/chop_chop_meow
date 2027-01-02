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

/// <summary>Simulation checks for mines: marking, building, supplying and mining one, and the end goal's mines.</summary>
public static class MineChecks {
    public static void Run(GameData data) {
        Test(CheckSafeMineStopsAtFiveMetresWithoutASupport, data);
        Test(CheckMineSitesAlignWithCliffs, data);
        Test(CheckMinedStoneOutputReceivesOnlyExcavatedStone, data);
        Test(CheckMinesAreMarkedAtCliffsOnceEach, data);
        Test(CheckWorkersSupplyAndFitTheMineWithAHammer, data);
        Test(CheckWorkerTakesTheFreeHammerFromTheRack, data);
        Test(CheckPlayerFitsTheFrameAndExcavatesWithTheirTools, data);
        Test(CheckPlayerDeliversOnlyWhatAMineStillNeeds, data);
        Test(CheckHaulAndBuildDoNotUseMiningSlots, data);
        Test(CheckFullMineAssignsSurfaceJobs, data);
        Test(CheckOpenMineDoesNotOfferBuild, data);
        Test(CheckVisibleMinersAdvanceTheFaceAndCarryStoneToStorage, data);
        Test(CheckOnlyAvailableMinersUnload, data);
        Test(CheckAMinerFetchesNoPickaxeForAFullMineWithNowhereToUnload, data);
        Test(CheckAMinerHoldingALoadNothingTakesDoesNotMine, data);
        Test(CheckFullMineUnloadsIntoAPackingStationPackingStone, data);
        Test(CheckAFullyExcavatedMineStopsAtItsLastLayer, data);
        Test(CheckExcavatingExposesAnIndividualOreDeposit, data);
        MineOreChecks.Run(data);
        MineSupportChecks.Run(data);
        MineCaveInChecks.Run(data);
        Test(CheckEndGoalsWantAWorkingMineOnEveryOre, data);
    }

    private static void CheckSafeMineStopsAtFiveMetresWithoutASupport(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        OpenMine(mine);
        Give(world, "steel_pick", 1);
        for (int i = 0; i < 8; i++) MineOreSteps.ExcavateLayer(world, mine);
        var passage = new MinePassage(mine);
        Require(passage.OpenLength == 5, "the shallow start must reach the first support");
        world.Player = passage.At(4.2f);
        Require(world.Mines.WorkBlock(mine)?.Contains("support") == true,
            "a mine with empty Supply must stop before the first unsupported section");
    }

    private static void CheckMineSitesAlignWithCliffs(GameData data) {
        foreach (var cliff in Cliff.All) {
            Require(Cliff.Nearest(cliff.MineSpot) == cliff, "each aligned site must belong to its own cliff");
            var marking = FundedWorld(data); marking.Player = cliff.MineSpot + cliff.Face * 3;
            Require(marking.Construction.Build(ThingKind.Mine, cliff.MineSpot + cliff.Along + cliff.Face)?.Pos == cliff.MineSpot, "every aligned site must remain markable and snap correctly");
            var outward = cliff.Face;
            var basis = Basis.FromEuler(MineModel.Yaw(cliff.Face));
            var renderedOut = basis * Vector3.Back;
            var renderedHeader = basis * Vector3.Right;
            Require(outward.Dot(cliff.Face) > .999f && Math.Abs(outward.Dot(cliff.Along)) < .001f,
                "a mine must face outward from its own cliff rather than a common camera direction");
            Require(new Vector2(renderedOut.X, renderedOut.Z).Dot(outward) > .999f && Math.Abs(new Vector2(renderedHeader.X, renderedHeader.Z).Dot(cliff.Along)) > .999f,
                "the rendered portal must face out from its cliff");
            Require(cliff.MineSpot.IsEqualApprox(cliff.Center + cliff.Face * 4.2f), "each new entrance must project directly from its cliff center");
        }
    }

    private static void CheckMinesAreMarkedAtCliffsOnceEach(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.Of(ThingKind.Iron);
        world.Player = cliff.MineSpot + cliff.Face * 3;
        Require(world.Construction.PlacementBlock(ThingKind.Mine, world.Player + cliff.Face * 15) != null, "a mine must be marked at a cliff, not out in the valley");
        int carried = world.Backpack.Count;
        var mine = MarkMine(world);
        Require(mine.Pos == cliff.MineSpot, "marking must snap to the cliff's mine spot");
        Require(mine.MineStage == MineStage.Marked, "marking must leave the mine in the marked stage");
        Require(world.Backpack.Count == carried, "marking must be free");
        Require(world.Construction.Build(ThingKind.Mine, cliff.MineSpot - cliff.Along * 2) == null && world.Things.Count(t => t.Kind == ThingKind.Mine) == 1, "a cliff must take only one mine");
        Require(Cliff.All.All(c => world.CanStand(c.MineSpot) && world.CanStand(Mines.Door(new Thing { Kind = ThingKind.Mine, Pos = c.MineSpot }))), "every cliff's mine spot and entrance must be open ground");
        Require(world.CanStand(mine.Pos - cliff.Face * 3.4f), "marking a mine must open a walkable entrance");
        Require(world.Construction.PlacementBlock(ThingKind.Chest, mine.Pos - cliff.Face * 1.4f) == "Leave the mine entrance clear.",
            "a chest must not block the route through a marked mine's doorway");
        Require(!world.CanStand(mine.Pos - cliff.Face * 6), "unexcavated rock must block walking");
        var coal = MarkMine(world, ThingKind.Coal);
        Require(Mines.Ore(coal) == "coal" && Mines.Ore(mine) == "iron_ore", "each mine must be identified by the ore of its own cliff");
    }

    private static void CheckWorkersSupplyAndFitTheMineWithAHammer(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        var cliff = Cliff.Nearest(mine.Pos);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3 - cliff.Along * 2));
        foreach (var (item, amount) in data.Mine.Materials) chest.Inventory.Add(item, amount);
        chest.Inventory.Add("wood", 20);
        var worker = AddWorker(world, chest.Pos);
        world.Assign(worker, mine);
        var station = TakeEverything(world, world.Add(ThingKind.Toolstation, chest.Pos + cliff.Along * 2));
        station.Inventory.Add("steel_pick", 1);

        Work(world, data.DaySeconds, () => mine.MineStage == MineStage.Supplied);
        Require(mine.MineStage == MineStage.Supplied, $"a worker must finish hauling with the mine supplied: chest wood {chest.Inventory["wood"]}, bag {worker.Bag.Count}");
        Require(mine.Inventory.Count == 0, $"a supplied mine must have used up the materials hauled to it: chest wood {chest.Inventory["wood"]}, bag {worker.Bag.Count}");
        Require(chest.Inventory["wood"] == 20, $"a worker must leave the surplus wood in storage: chest wood {chest.Inventory["wood"]}, bag {worker.Bag.Count}");
        Require(chest.Inventory["stone"] == 0, $"a worker must leave stone in storage: chest wood {chest.Inventory["wood"]}, bag {worker.Bag.Count}");
        Require(chest.Inventory["iron_bar"] == 0, $"a worker must leave iron bars in storage: chest wood {chest.Inventory["wood"]}, bag {worker.Bag.Count}");
        Require(worker.Bag.Count == 0, $"a worker must deliver everything it carried: chest wood {chest.Inventory["wood"]}, bag {worker.Bag.Count}");

        // Give the worker time to start fitting the frame so the test catches progress made without a hammer.
        Work(world, 30);
        Require(mine.MineStage == MineStage.Supplied, "fitting the frame must not start without a hammer");
        Require(mine.Progress == 0, "fitting the frame must show no progress without a hammer");
        Require(worker.Status.Contains("hammer"), "a worker without a hammer must say so");
        Require(station.Inventory["steel_pick"] == 1, "a worker hauling materials needs no pickaxe and puts it back");
        station.Inventory.Add("wood_hammer", 1);
        float started = world.Time;
        Work(world, data.DaySeconds * 3, () => mine.MineStage == MineStage.Open);
        Require(mine.MineStage == MineStage.Open && world.Time - started >= world.Mines.StageSeconds, "a worker with a hammer must fit the frame in about one working day");
        Require(!World.HasDuty(worker, mine.Id, JobKind.Build) && World.HasDuty(worker, mine.Id, JobKind.Haul) && World.HasDuty(worker, mine.Id, JobKind.Mine),
            "the builder should lose Build once the mine opens and keep Haul and Mine");
    }

    private static void CheckWorkerTakesTheFreeHammerFromTheRack(GameData data) {
        var world = EmptyWorld(data);
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        mine.MineStage = MineStage.Supplied;
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, mine.Pos + cliff.Face * 2));
        rack.Inventory.Add("steel_hammer", 1);
        rack.Inventory.Add("wood_hammer", 1);
        world.Player = rack.Pos + cliff.Along;
        world.Hold(rack.Inventory, SlotOf(rack.Inventory, "steel_hammer"), 1);
        Require(world.Held is { Item: "steel_hammer" }, "the player is holding the steel hammer from the rack");
        var worker = AddWorker(world, world.Player);
        world.SetDuty(worker, mine, JobKind.Build, true);
        Work(world, 10, () => mine.Progress > 0);
        Require(worker.Tool == "wood_hammer" && mine.Progress > 0 && world.Held is { Item: "steel_hammer" },
            "the worker takes the free wooden mallet and fits the frame while the player still holds the steel hammer");
    }

    private static void CheckPlayerFitsTheFrameAndExcavatesWithTheirTools(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        world.Player = Mines.Door(mine);
        world.Gather(mine, 1);
        Require(mine.Progress == 0 && world.GatherBlock(mine)?.Contains("Deliver") == true, "the marked entrance goes directly to frame supplies");
        Give(world, data.Mine.Materials);
        foreach (var (item, amount) in data.Mine.Materials) world.Mines.Supply(mine, item, amount);
        var said = new List<string>();
        world.Notify = said.Add;
        world.Tick(.1f);
        Require(mine.MineStage == MineStage.Supplied, "the delivered materials should let the player fit the frame");
        Require(said.Contains("The iron mine has its 50 Wood, 10 Iron bar, 50 Stone. You or a worker with a hammer can fit the frame."),
            $"a supplied mine should name the materials it took: {string.Join(" | ", said)}");
        world.Gather(mine, 1);
        Require(mine.Progress == 0 && world.GatherBlock(mine)?.Contains("hammer") == true, $"fitting the frame should need a hammer: {world.GatherBlock(mine)}");
        Give(world, "wood_hammer", 1);
        for (float held = 0; held <= world.Mines.StageSeconds && mine.MineStage == MineStage.Supplied; held++) world.Gather(mine, 1);
        Require(mine.MineStage == MineStage.Open, "a player holding right mouse on a supplied mine with a hammer should fit its frame in a working day");
        var cliff = Cliff.Of(ThingKind.Iron);
        world.Player = mine.Pos - cliff.Face * 4.5f;
        world.Gather(mine, 2);
        Require(mine.Output!.Count == 0 && world.GatherBlock(mine)?.Contains("pickaxe") == true, "excavating the mine must require a pickaxe");
        Give(world, "steel_pick", 1);
        Require(!world.CanStand(mine.Pos - cliff.Face * 5.4f), "rock beyond the starter passage must be solid");
        world.Gather(mine, 2);
        Require(mine.Output["stone"] == 1 && mine.Output.Count == 1 && world.CanStand(mine.Pos - cliff.Face * 5.4f),
            "excavating one layer must produce stone and open its floor");

    }

    private static void CheckPlayerDeliversOnlyWhatAMineStillNeeds(GameData data) {
        var world = FundedWorld(data);
        var other = MarkMine(world, ThingKind.Coal);
        world.Player = other.Pos + Vector2.One;
        Give(world, "wood", 60); Give(world, "stone", 10);
        world.Mines.Supply(other, "wood", 60); world.Mines.Supply(other, "stone", 10);
        Require(other.Inventory["wood"] == data.Mine.Materials["wood"],
            "delivering from the backpack must hand over only the wood the mine still needs");
        Require(other.Inventory["stone"] == 10,
            "delivering from the backpack must hand over only the stone the mine still needs");
        Require(world.Backpack["wood"] == 10, "delivering from the backpack must leave the spare wood with the player");
    }

    private static void CheckHaulAndBuildDoNotUseMiningSlots(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        var cliff = Cliff.Nearest(mine.Pos);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3));
        chest.Inventory.Add("wood", 12);
        var miners = Enumerable.Range(0, 3).Select(_ => AddWorker(world, chest.Pos + cliff.Along)).ToArray();
        var hauler = AddWorker(world, chest.Pos);
        var builder = AddWorker(world, chest.Pos);
        world.SetDuty(hauler, mine, JobKind.Haul, true);
        foreach (var miner in miners) world.SetDuty(miner, mine, JobKind.Mine, true);
        Require(miners.All(w => World.HasDuty(w, mine.Id, JobKind.Mine)), "a hauler must leave all three mining slots free");

        world.SetDuty(builder, mine, JobKind.Build, true);
        Require(World.HasDuty(builder, mine.Id, JobKind.Build), "a full mining crew must not refuse a builder");
        var lateHauler = AddWorker(world, chest.Pos);
        world.SetDuty(lateHauler, mine, JobKind.Haul, true);
        Require(World.HasDuty(lateHauler, mine.Id, JobKind.Haul), "a full mining crew must not refuse a new hauler");
        world.SetDuty(lateHauler, mine, JobKind.Mine, true);
        Require(!World.HasDuty(lateHauler, mine.Id, JobKind.Mine), "a haul job must not let a fourth worker take a mining slot");

        world.SetDuty(hauler, mine, JobKind.Haul, false);
        Work(world, 30, () => mine.Inventory["wood"] == 12);
        Require(mine.Inventory["wood"] == 12, "the new hauler must still deliver materials when the mining crew is full");

        world.SetDuty(miners[0], mine, JobKind.Mine, false);
        world.SetDuty(lateHauler, mine, JobKind.Mine, true);
        Require(World.HasDuty(lateHauler, mine.Id, JobKind.Mine), "a hauler can also mine once a mining slot is free");
    }

    private static void CheckFullMineAssignsSurfaceJobs(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        var miners = Enumerable.Range(0, 3).Select(_ => AddWorker(world, world.Player)).ToArray();
        foreach (var miner in miners) world.SetDuty(miner, mine, JobKind.Mine, true);

        var helper = AddWorker(world, world.Player);
        world.Assign(helper, mine);
        Require(World.HasDuty(helper, mine.Id, JobKind.Build) && World.HasDuty(helper, mine.Id, JobKind.Haul),
            "assigning a worker to a full mine must still give them Build and Haul");
        Require(!World.HasDuty(helper, mine.Id, JobKind.Mine), "bulk assignment must not give a fourth worker a mining slot");

        world.Assign(miners[0], mine);
        Require(miners.All(w => World.HasDuty(w, mine.Id, JobKind.Mine)),
            "assigning a current miner to the same full mine must preserve their mining slot");
    }

    private static void CheckOpenMineDoesNotOfferBuild(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world); mine.MineStage = MineStage.Open;
        var worker = AddWorker(world, world.Player);
        world.SetDuty(worker, mine, JobKind.Build, true);
        Require(!World.HasDuty(worker, mine.Id, JobKind.Build), "a finished mine should not accept a new Build job");
        world.Assign(worker, mine);
        Require(!World.HasDuty(worker, mine.Id, JobKind.Build) && World.HasDuty(worker, mine.Id, JobKind.Mine) &&
            World.HasDuty(worker, mine.Id, JobKind.Haul), "assigning a worker to a finished mine should give only Haul and Mine");
    }

    private static void CheckVisibleMinersAdvanceTheFaceAndCarryStoneToStorage(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        mine.MineStage = MineStage.Open;
        var cliff = Cliff.Nearest(mine.Pos);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3));
        var crew = Enumerable.Range(0, 3).Select(_ => AddWorker(world, chest.Pos + cliff.Along)).ToList();
        foreach (var w in crew) { w.Tool = "steel_pick"; world.Assign(w, mine); }
        Require(crew.All(w => World.HasDuty(w, mine.Id, JobKind.Mine)), "a mine must take three miners");

        Work(world, 20, () => mine.Output!["stone"] > 0 && crew.All(w => w.WorkState == WorkerWorkState.Digging));
        Require(crew.All(w => w.WorkState == WorkerWorkState.Digging && world.Sees(w) && (w.Pos - mine.Pos).Dot(cliff.Face) < -2.28f),
            $"all three miners must work in sight inside the passage: {string.Join(", ", crew.Select(w => $"{w.Pos} {w.Status}"))}");
        Require(mine.Output!["stone"] == mine.Output.Count, "excavating the rock face must bring out only stone");

        mine.Output.Add("stone", mine.Output.StackSize - mine.Output["stone"]);
        Work(world, 8, () => crew.Any(w => w.Bag["stone"] > 0));
        var hauler = crew.FirstOrDefault(w => w.Bag["stone"] > 0);
        Require(hauler != null && hauler.Bag["stone"] == 12 && (hauler.Pos - mine.Pos).Dot(cliff.Face) < -2.28f,
            "a miner must pick up a load of stone inside the mine");
        Work(world, 60, () => chest.Inventory["stone"] >= 12);
        Require(chest.Inventory["stone"] == 12 && hauler.Bag.Count == 0, "the miner must carry the load through the entrance to storage");
        int removed = mine.MineExcavated;
        Work(world, 10, () => mine.MineExcavated > removed);
        Require(mine.MineExcavated > removed, "excavation must resume once a load is out");

        RemoveThings(world, t => t == chest);
        var said = new List<string>();
        world.Notify = said.Add;
        mine.Output.Add("stone", mine.Output.StackSize - mine.Output["stone"]);
        int held = mine.Output.Count;
        var passage = new MinePassage(mine);
        Work(world, 15);
        Require(said.Count(m => m.Contains("iron mine has stone and nowhere to carry it")) == 1 && mine.Output.Count == held
            && new MinePassage(mine).Face == passage.Face, $"a full mine with no storage must stop and say so once: {string.Join(" | ", said)}");

        var saved = new World(data, false); saved.Deserialize(world.Serialize());
        var loaded = saved.Find(mine.Id)!;
        var floor = passage.At(passage.OpenLength - .1f);
        Require(loaded.MineStage == MineStage.Open && loaded.Output!["stone"] == held && saved.CanStand(floor) && !saved.CanStand(passage.Face + passage.Inward * .1f),
            "a save must keep the fitted frame, output, and the exact extent of walkable floor");
        Require(!world.Construction.Dismantle(mine), "an excavated passage must stay part of the cliff");

        // A miner dismissed mid-haul leaves their load in a recovery box.
        TakeEverything(world, world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3));
        // The miners waited in the clearing while the mine had nowhere to unload, and walk back.
        Work(world, 90, () => crew.Any(w => w.Bag.Count > 0));
        var carrier = crew.First(w => w.Bag.Count > 0);
        world.Fire(carrier);
        Require(world.Things.Any(t => t.Kind == ThingKind.Grave && t.Inventory["stone"] == 12), "dismissing a miner must not lose the load they carry");
    }

    private static void CheckAMinerFetchesNoPickaxeForAFullMineWithNowhereToUnload(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world); OpenMine(mine);
        mine.Output!.Add("stone", mine.Output.StackSize);
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, mine.Pos + Cliff.Nearest(mine.Pos).Face * 4));
        rack.Inventory.Add("steel_pick", 1);
        var miner = Staff(world, mine, JobKind.Mine);
        Work(world, 20);
        Require(rack.Inventory["steel_pick"] == 1 && miner.Tool == "", "a miner should not fetch a pickaxe for a full mine with nowhere to unload");
    }

    /// <summary>Mining moves the mine's output into the miner's hands, so a miner holding a load nothing takes does not mine.</summary>
    private static void CheckAMinerHoldingALoadNothingTakesDoesNotMine(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world); OpenMine(mine);
        var miner = Staff(world, mine, JobKind.Mine);
        miner.Tool = "steel_pick"; miner.Bag.Add("berries", 6);
        Work(world, 20);
        Require(miner.Bag["berries"] == 6 && mine.Output!.Count == 0 && miner.WorkState != WorkerWorkState.Digging,
            $"a miner holding berries nothing takes should not mine: {miner.Status}, the mine holds {mine.Output!.Count}");
    }

    private static void CheckFullMineUnloadsIntoAPackingStationPackingStone(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world); mine.MineStage = MineStage.Open;
        var cliff = Cliff.Nearest(mine.Pos);
        var packer = world.Add(ThingKind.Packer, mine.Pos + cliff.Face * 3);
        world.SetPacking(packer, "stone");
        var miner = AddWorker(world, packer.Pos + cliff.Along);
        miner.Tool = "steel_pick"; world.Assign(miner, mine);
        mine.Output!.Add("stone", mine.Output.StackSize);
        Work(world, 60, () => packer.Inventory["stone"] > 0);
        Require(packer.Inventory["stone"] == 12, "with no chest, a load of a full mine’s stone should go to a packing station packing stone");
    }

    private static void CheckOnlyAvailableMinersUnload(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        var cliff = Cliff.Nearest(mine.Pos);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3));
        var builder = AddWorker(world, mine.Pos);
        world.SetDuty(builder, mine, JobKind.Build, true);
        mine.MineStage = MineStage.Open;
        var elsewhere = AddWorker(world, chest.Pos);
        var tree = world.Add(ThingKind.Tree, chest.Pos + cliff.Face * 3, 100);
        world.SetDuty(elsewhere, tree, JobKind.Gather, true);
        world.SetDuty(elsewhere, mine, JobKind.Mine, true);
        // This earlier-hired worker has no axe for the tree and no pickaxe for the mine.
        var miner = AddWorker(world, Mines.Door(mine)); miner.Tool = "steel_pick";
        world.SetDuty(miner, mine, JobKind.Mine, true);
        mine.Output!.Add("stone", mine.Output.StackSize);
        Work(world, 15, () => chest.Inventory["stone"] > 0);
        Require(chest.Inventory["stone"] == 12 && miner.Bag.Count == 0,
            "an active miner must unload even when earlier workers only build or have a mine duty while working elsewhere");
        Require(builder.Bag.Count == 0 && elsewhere.Bag.Count == 0,
            "workers without an active mining job must not take the full mine's stone");
    }

    private static void CheckAFullyExcavatedMineStopsAtItsLastLayer(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        OpenMine(mine);
        Give(world, "steel_pick", 1);
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        var inward = -Cliff.Of(ThingKind.Iron).Face;
        world.Player = mine.Pos + inward * 4.5f;
        int stone = 0;
        for (int layer = 0; layer < 112; layer++) {
            world.Gather(mine, 2);
            if (mine.Output!["stone"] == 0) break;
            stone += mine.Output["stone"];
            mine.Output.Clear();
            world.MovePlayer(inward * .25f);
        }
        Require(stone == 108 && world.GatherBlock(mine) == "The passage is fully excavated.", $"the passage should stop at 30 m after 108 stone, got {stone}");
        Require(!world.CanStand(mine.Pos + inward * 32.4f), "the rock beyond the last layer must stay solid");
    }

    private static void CheckEndGoalsWantAWorkingMineOnEveryOre(GameData data) {
        var world = FundedWorld(data);
        Achieve(world, "profit_week");
        Require(world.ProfitGoalMet && !world.EndGoalsComplete, "the profit goal alone must not complete the end goals");
        foreach (var ore in Cliff.Ores) { var mine = MarkMine(world, ore); if (ore != Cliff.Ores.Last()) OpenMine(mine); }
        Require(!world.EndGoalsComplete, "an unfinished mine must not count");
        OpenMine(world.Things.Last(t => t.Kind == ThingKind.Mine));
        Require(world.EndGoalsComplete, "a working mine on every ore and a week of profit must complete the end goals");
    }

    private static void CheckExcavatingExposesAnIndividualOreDeposit(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        OpenMine(mine);
        Give(world, "steel_pick");
        for (int strike = 0; strike < 4; strike++) {
            var passage = new MinePassage(mine);
            world.Player = passage.At(passage.OpenLength - .82f);
            world.Gather(mine, 2);
        }
        var open = new MinePassage(mine);
        var deposit = world.ThingsOf(ThingKind.Iron).SingleOrDefault(t => open.Contains(t.Pos));
        Require(deposit != null && deposit.Remaining > 0, "excavating the first metre must expose one mineable iron deposit");
        Require(mine.Output!["stone"] == 4 && mine.Output.Count == 4 && world.Backpack["iron_ore"] == 0,
            "excavating the face must yield stone without taking the exposed ore");
        world.Player = open.At(open.Depth(deposit!.Pos));
        world.ResetGather();
        world.Gather(deposit, 2);
        Require(world.Backpack["iron_ore"] == 4 && mine.Output.Count == 4,
            "working the individual deposit with a pickaxe must bring loose ore into the backpack and no more stone");
    }

    /// <summary>A worker carrying stone from elsewhere cannot put it in the mine's excavation output.</summary>
    private static void CheckMinedStoneOutputReceivesOnlyExcavatedStone(GameData data) {
        var world = EmptyWorld(data);
        var cliff = Cliff.Of(ThingKind.Coal);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        var worker = AddWorker(world, cliff.MineSpot + cliff.Face * 3);
        worker.Bag.Add("stone", 4);
        Work(world, 30);
        Require(mine.Output!["stone"] == 0 && worker.Bag["stone"] == 4, $"a worker should keep stone nothing takes rather than put it in the mine output: {worker.Status}");
    }
}
