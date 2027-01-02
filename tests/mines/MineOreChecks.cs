using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static ExplosiveSteps;
using static MineOreSteps;
using static PlayerSteps;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>Real reserves, bootstrap ore and recovery from a saved mine.</summary>
internal static class MineOreChecks {
    internal static void Run(GameData data) {
        Test(CheckWorkerCarriesCoalAroundAChestInThePassage, data);
        Test(CheckFirstCliffsFundTheMineAndFirstSteelBatch, data);
        Test(CheckAnExposedDepositFeedsAWorkerCarry, data);
        Test(CheckMiningRecoversTheSurveyReserveExactly, data);
        Test(CheckSavedDeepDepositsKeepTheirOreAndExactReport, data);
        Test(CheckADeepMineRestoresTheTimberGoalAndExposesItsRemainingOre, data);
        Test(CheckPartialAndExhaustedDepositsSurviveAResume, data);
        Test(CheckABlastAtTheEntranceCannotResetTheMine, data);
    }

    private static void CheckWorkerCarriesCoalAroundAChestInThePassage(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.Of(ThingKind.Coal);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        world.Player = Mines.Door(mine);
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        while (mine.MineExcavated < 13) ExcavateLayer(world, mine);
        var ore = world.ThingsOf(ThingKind.Coal)[1];
        var passage = new MinePassage(mine);
        world.Add(ThingKind.Chest, new Vector2(70, 128));
        Require(!world.CanStand(passage.At(passage.Depth(ore.Pos))), "the chest must block the centre of the passage next to the deposit");
        var receiver = TakeEverything(world, world.Add(ThingKind.Chest, cliff.MineSpot + cliff.Face * 3));
        var worker = AddWorker(world, passage.Door);
        worker.Tool = "steel_pick";
        world.Assign(worker, ore);
        Work(world, 45, () => ore.Remaining < 134);
        Require(ore.Remaining == 130 && passage.Contains(worker.Pos) && worker.Pos.DistanceTo(ore.Pos) <= 1.35f,
            $"the worker should mine within pickaxe reach inside the passage, but says '{worker.Status}' with {ore.Remaining} coal left");
        Work(world, 45, () => receiver.Inventory["coal"] >= 12);
        Require(receiver.Inventory["coal"] == 12 && ore.Remaining == 122 && world.ThingsOf(ThingKind.Coal)[0].Remaining == 134,
            "the worker must deliver a load from the assigned deposit and leave the other deposit alone");
    }

    private static void CheckFirstCliffsFundTheMineAndFirstSteelBatch(GameData data) {
        var world = new World(data) { Diary = { Quiet = true } };
        ShutDens(world);
        Give(world, "steel_pick");
        Give(world, "wood_hammer");
        var iron = world.ThingsOf(ThingKind.Iron).OrderBy(t => t.Pos.DistanceSquaredTo(Terrain.Spawn)).First();
        var coal = world.ThingsOf(ThingKind.Coal).OrderBy(t => t.Pos.DistanceSquaredTo(Terrain.Spawn)).First();
        int bars = data.Mine.Materials["iron_bar"] + data.Buildings[ThingKind.Anvil].Cost["iron_bar"]
            + data.Buildings[ThingKind.Reinforced].Cost["iron_bar"] + data.Recipes["steel_bar"].Inputs["iron_bar"];
        GatherUntil(world, iron, "iron_ore", bars * data.Recipes["iron_bar"].Inputs["iron_ore"]);
        GatherUntil(world, coal, "coal", bars + data.Recipes["steel_bar"].Inputs["coal"] + 1);
        var furnace = world.Add(ThingKind.Furnace, world.Player + Vector2.One);
        world.SetRecipe(furnace, "iron_bar");
        world.LoadBatch(furnace, bars);
        CompleteBatches(world, furnace, "iron_bar", bars);
        world.Collect(furnace);
        Require(world.Backpack["iron_bar"] == bars, "the first cliffs must pay for the mine frame, the first steel stations and one steel smelt");

        // Only the two mined inputs above are under test. The other frame and station materials stand in for gathering wood and stone.
        Give(world, "wood", data.Mine.Materials["wood"] + data.Buildings[ThingKind.Reinforced].Cost["wood"]);
        Give(world, "stone", data.Mine.Materials["stone"] + data.Buildings[ThingKind.Reinforced].Cost["stone"] + data.Buildings[ThingKind.Anvil].Cost["stone"]);
        var cliff = Cliff.Nearest(iron.Pos);
        world.Player = cliff.MineSpot + cliff.Face * 2;
        var mine = world.Construction.Build(ThingKind.Mine, cliff.MineSpot)!;
        foreach (var (item, count) in data.Mine.Materials) Require(world.Mines.Supply(mine, item, count) == count, $"the player must supply {item} to the mine");
        world.Tick(.1f);
        world.Player = Mines.Door(mine);
        world.Gather(mine, world.Mines.StageSeconds);
        Require(mine.MineStage == MineStage.Open, "ore mined at the first cliff must let the player open their first mine");
        var forge = BuildAt(world, ThingKind.Reinforced, Site(31, 25));
        BuildAt(world, ThingKind.Anvil, Site(28, 25));
        world.Player = forge.Pos;
        world.SetRecipe(forge, "steel_bar");
        world.LoadBatch(forge, 1);
        CompleteBatches(world, forge, "steel_bar", 2, pump: true);
    }

    private static void CheckAnExposedDepositFeedsAWorkerCarry(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        while (mine.MineExcavated < 4) ExcavateLayer(world, mine);
        world.Tick(0);
        var ore = world.ThingsOf(ThingKind.Iron).Single();
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, cliff.MineSpot + cliff.Face * 3));
        var worker = AddWorker(world, chest.Pos + cliff.Along);
        worker.Tool = "steel_pick";
        world.Assign(worker, ore);
        Work(world, 45, () => chest.Inventory["iron_ore"] >= 12);
        Require(chest.Inventory["iron_ore"] == 12 && ore.Remaining == 122 && mine.Output!.Count == 4,
            $"a worker must mine a load of ore and take it to storage: {worker.Status}, {ore.Remaining} left, {worker.Bag.Count} carried, {chest.Inventory["iron_ore"]} stored");
    }

    private static void CheckMiningRecoversTheSurveyReserveExactly(GameData data) {
        foreach (var cliff in Cliff.All) {
            var world = FundedWorld(data);
            var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
            OpenMine(mine);
            world.Player = Mines.Door(mine);
            MineCaveInSteps.SetCaveInRolls(world);
            world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
            Give(world, "steel_pick");
            var reported = MineOre.MaximumRecoverableAt(world, cliff);
            string item = World.ResourceItem(cliff.Ore);
            bool mixed = cliff != Cliff.Of(cliff.Ore);
            string companion = cliff.Ore == ThingKind.Iron ? "coal" : "iron_ore";
            Require(mixed ? reported.Count == 2 && reported.GetValueOrDefault(item) == 804 && reported.GetValueOrDefault(companion) == 268
                : reported.Count == 1 && reported.GetValueOrDefault(item) == 1072, $"{cliff.Ore} cliff must report its exact recoverable ore");
            var recovered = new Dictionary<string, int>();
            int stone = 0, deposits = 0;
            for (int layer = 0; layer < 108; layer++) {
                ExcavateLayer(world, mine);
                stone += mine.Output!["stone"];
                world.Player = Mines.Door(mine);
                Require(world.Transfer(mine.Output, world.Backpack, "stone", 1) == 1, "stone must be takeable at the entrance");
                Drop(world, "stone");
                foreach (var ore in Cliff.Ores)
                    foreach (var deposit in world.ThingsOf(ore)) {
                        if (deposit.Remaining == 0) continue;
                        deposits++;
                        string resource = World.ResourceItem(ore);
                        recovered[resource] = recovered.GetValueOrDefault(resource) + WorkOreToExhaustion(world, mine, deposit);
                    }
            }
            Require(stone == 108 && deposits == 8 && recovered.Count == reported.Count && reported.All(yield => recovered.GetValueOrDefault(yield.Key) == yield.Value),
                $"the full passage must yield 108 stone and exactly its surveyed reserve, found {stone} stone and {world.Goods(recovered)}");
            Require(!world.Mines.HasExposedOre(mine) && world.GatherBlock(mine) == "The passage is fully excavated.",
                "the mine must run out of ore and new ground");
        }
    }

    private static void CheckSavedDeepDepositsKeepTheirOreAndExactReport(GameData data) {
        var world = FundedWorld(data);
        var iron = GeologicalSurveyReview.InlandIronCliff;
        var mine = world.Add(ThingKind.Mine, iron.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        world.Player = Mines.Door(mine);
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        ExcavateAndCollectStone(world, mine, 108);
        var deep = world.ThingsOf(ThingKind.Coal).Where(deposit => deposit.MineDepositOf == mine.Id).ToArray();
        var spent = deep[0];
        var partial = deep[1];
        KeepOriginalMineDeposit(world, spent, ThingKind.Iron, 0);
        KeepOriginalMineDeposit(world, partial, ThingKind.Iron, 89);

        var restored = EmptyWorld(data);
        restored.Deserialize(world.Serialize());
        var workingMine = restored.Find(mine.Id)!;
        var ore = restored.Find(partial.Id)!;
        Require(workingMine.MineExcavated == 108 && restored.Find(spent.Id) is { Kind: ThingKind.Iron, Remaining: 0 }
            && ore is { Kind: ThingKind.Iron, Remaining: 89 }, "the deep deposits must load at their original IDs with the same ore and quantities");
        restored.Player = iron.MineSpot + iron.Face * 5;
        restored.Look();
        Require(restored.GeologicalSurveys.Order(restored.Player, 100), "the settlement can order a survey of the restored mine's zone");
        int zone = restored.GeologicalSurveys.Pending!.Value.ZoneId;
        RunUntilDawn(restored);
        RunUntilDawn(restored);
        var report = restored.GeologicalSurveys.Report(zone).Single(site => site.Position == iron.MineSpot).Reserve;
        Require(report.Count == 1 && report.GetValueOrDefault("iron_ore") == 1072,
            "the report must count the original iron deposits, including the one already spent");
        Require(WorkOreToExhaustion(restored, workingMine, ore) == 89, "the saved deep deposit must let the player mine its remaining iron");
    }

    private static void CheckADeepMineRestoresTheTimberGoalAndExposesItsRemainingOre(GameData data) {
        var world = FundedWorld(data);
        MineCaveInSteps.SetCaveInRolls(world);
        var iron = GeologicalSurveyReview.InlandIronCliff;
        var mine = world.Add(ThingKind.Mine, iron.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        world.Player = Mines.Door(mine);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        ExcavateAndCollectStone(world, mine, 89);
        var deep = world.ThingsOf(ThingKind.Coal).Single(deposit => deposit.MineDepositOf == mine.Id);
        KeepOriginalMineDeposit(world, deep, ThingKind.Iron, 89);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);

        var restored = EmptyWorld(data);
        restored.Deserialize(CopyMineSaveBeforeSafety(world));
        var workingMine = restored.Find(mine.Id)!;
        var ore = restored.Find(deep.Id)!;
        Require(workingMine.MineExcavated == 89 && workingMine.MineSafety == MineSafety.WorkSafely
            && ore is { Kind: ThingKind.Iron, Remaining: 89 }, "a mine from before supports must load its original ore, quantity and depth");
        Require(restored.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active && restored.CanBuy(Schematics.MetalworkingBook),
            "a loaded mine that already reached the timber limit must reveal both the goal and the listing");
        var report = MineOre.MaximumRecoverableAt(restored, iron);
        Require(report.Count == 2 && report.GetValueOrDefault("iron_ore") == 938 && report.GetValueOrDefault("coal") == 134,
            "the report must count the existing iron layer and the deeper coal still to expose");
        Require(WorkOreToExhaustion(restored, workingMine, ore) == 89, "the saved deposit must let the player mine its remaining iron");
        restored.Player = Mines.Door(workingMine);
        MineCaveInSteps.SetCaveInRolls(restored);
        restored.Mines.SetSafety(workingMine, MineSafety.DigWithoutSupports);
        ExcavateAndCollectStone(restored, workingMine, 108);
        var coal = restored.ThingsOf(ThingKind.Coal).Single(deposit => deposit.MineDepositOf == mine.Id);
        Require(WorkOreToExhaustion(restored, workingMine, coal) == 134
            && MineOre.MaximumRecoverableAt(restored, iron).OrderBy(pair => pair.Key).SequenceEqual(report.OrderBy(pair => pair.Key)),
            "deeper excavation after loading must expose the predicted coal while preserving the original reserve report");
    }

    private static void CheckPartialAndExhaustedDepositsSurviveAResume(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        world.Player = Mines.Door(mine);
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        while (mine.MineExcavated < 13) ExcavateLayer(world, mine);
        var first = world.ThingsOf(ThingKind.Iron)[0];
        var second = world.ThingsOf(ThingKind.Iron)[1];
        Require(WorkOreToExhaustion(world, mine, first) == 134, "the first deposit must be spent");
        world.Player = Mines.Door(mine);
        Require(!world.Near(second, 10), "ore in reach across the rock must be worked from inside the passage");
        var passage = new MinePassage(mine);
        world.Player = passage.At(passage.Depth(second.Pos));
        world.ResetGather();
        world.Gather(second, data.GatherSeconds);
        var resumed = EmptyWorld(data);
        MineCaveInSteps.SetCaveInRolls(resumed);
        resumed.Deserialize(world.Serialize());
        Require(resumed.Find(first.Id)?.Remaining == 0 && resumed.Find(second.Id)?.Remaining == 130,
            "the same taken and untouched ore must survive a save and reload");
        var reopened = resumed.Find(mine.Id)!;
        while (reopened.MineExcavated < 24) ExcavateLayer(resumed, reopened);
        Require(resumed.ThingsOf(ThingKind.Iron).Count == 3 && resumed.Find(first.Id)?.Remaining == 0,
            "advancing after reload must expose the next deposit once and leave spent deposits empty");
    }

    private static void CheckABlastAtTheEntranceCannotResetTheMine(GameData data) {
        var world = FundedWorld(data);
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        Give(world, "steel_pick");
        while (mine.MineExcavated < 4) ExcavateLayer(world, mine);
        var deposit = world.ThingsOf(ThingKind.Iron).Single();
        var passage = new MinePassage(mine);
        var charge = PutDownCharge(world, passage.At(-4.5f));
        SetOff(world, charge, passage.At(-12));
        Require(world.Find(mine.Id) == mine && world.Find(deposit.Id) == deposit && mine.MineExcavated == 4,
            "blasting the marked site must leave the excavated passage and its deposit in the world");
    }
}
