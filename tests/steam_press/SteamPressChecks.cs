using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SteamEngineSteps;
using static SteamPressSteps;
using static WorldSteps;

internal static class SteamPressChecks {
    internal static void Run(GameData data) {
        Test(CheckBulkCoalLeavesRoomForWater, data);
        Test(CheckBulkWaterLeavesRoomForCoal, data);
        Test(CheckTargetedCoalMovesLeaveTheWaterSlotOpen, data);
        Test(() => CheckAnOverstockedPressRecoversItsOtherSlot(data, SteamEngineSlot.Coal));
        Test(() => CheckAnOverstockedPressRecoversItsOtherSlot(data, Water.Liquid));
        Test(CheckSteamPressMakesTheFourAnvilRecipesInHalfTheTime, data);
        Test(CheckThePressWaitsForEngineWaterCoalAndOperator, data);
        Test(CheckAWorkerPicksUpTheSavedPressBatch, data);
        Test(CheckPressOnlyRecipesUseNormalProduction);
        Test(CheckAQuarterTurnedPressKeepsItsWorkSpotReachable, data);
        Test(CheckTheSteamPressModelFitsTheStationCeiling);
        Test(CheckTheSteamPressWorkingTickAllocatesNothing, data);
    }

    private static void CheckBulkCoalLeavesRoomForWater(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, world.Player + Vector2.Down * 3);
        var supplies = press.SteamPress!.Supplies;
        Give(world, SteamEngineSlot.Coal, 24);
        Require(world.Transfer(world.Backpack, supplies, SteamEngineSlot.Coal, 24) == 12
            && world.Backpack[SteamEngineSlot.Coal] == 12, "A bulk load should fill one Coal slot and leave twelve Coal in the backpack.");
        string water = GiveWater(world);
        Require(world.Transfer(world.Backpack, supplies, water, 1) == 1 && supplies[Water.Liquid] == 3,
            "The water slot should still accept a bottle after a bulk load of Coal.");
        Require(world.Transfer(supplies, world.Backpack, SteamEngineSlot.Coal, 5) == 5, "Five Coal should come back out.");
        Require(world.Transfer(world.Backpack, supplies, SteamEngineSlot.Coal, 17) == 5
            && supplies[SteamEngineSlot.Coal] == 12 && supplies[Water.Liquid] == 3,
            "A Coal top-up should stop at twelve and leave the water in its slot.");
    }

    private static void CheckBulkWaterLeavesRoomForCoal(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, world.Player + Vector2.Down * 3);
        var supplies = press.SteamPress!.Supplies;
        string water = GiveWater(world, count: 8);
        Require(world.Transfer(world.Backpack, supplies, water, 8) == 4 && supplies[Water.Liquid] == 12,
            "A bulk pour from eight full bottles should empty four and leave twelve liters in the press.");
        Give(world, SteamEngineSlot.Coal, 24);
        Require(world.Transfer(world.Backpack, supplies, SteamEngineSlot.Coal, 24) == 12,
            "A full water slot should leave a complete Coal slot available.");
        Require(world.Transfer(supplies, world.Backpack, Water.Liquid, 2) == 2, "The empty bottles should accept two liters back.");
        string topUp = GiveWater(world);
        Require(world.Transfer(world.Backpack, supplies, topUp, 1) == 1 && supplies[Water.Liquid] == 12
            && supplies[SteamEngineSlot.Coal] == 12 && Vessels.LitersIn(world.Backpack, topUp) == 1,
            "A water top-up should stop at twelve and leave the unpoured liter in its bottle.");
    }

    private static void CheckTargetedCoalMovesLeaveTheWaterSlotOpen(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, world.Player + Vector2.Down * 3);
        var supplies = press.SteamPress!.Supplies;
        var chest = world.Add(ThingKind.Chest, world.Player + Vector2.Right * 3);
        Give(world, SteamEngineSlot.Coal, 36);
        int source = Enumerable.Range(0, world.Backpack.Layout.Count).First(at => world.Backpack.Layout[at].Item == SteamEngineSlot.Coal);
        Require(world.TransferSlot(world.Backpack, supplies, source, 0, SteamEngineSlot.Coal, 24) == 12
            && world.TransferSlot(world.Backpack, supplies, source, 1, SteamEngineSlot.Coal, 24) == 0,
            "Exact-cell moves must respect the Coal limit even when targeting the remaining space.");
        Require(world.Transfer(world.Backpack, chest.Inventory, SteamEngineSlot.Coal, 24) == 24,
            "Bulk moves to ordinary storage should still take the entire load.");
    }

    private static void CheckAnOverstockedPressRecoversItsOtherSlot(GameData data, string excess) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, world.Player + Vector2.Down * 3);
        // Older presses could store the same supply in both slots. Keep that saved layout for the recovery check.
        Require(press.SteamPress!.Supplies.Add(excess, 17) == 17, "The old press fixture needs two stacks of one supply.");
        int id = press.Id;
        world.Deserialize(world.Serialize());
        var supplies = world.Find(id)!.SteamPress!.Supplies;
        Require(supplies[excess] == 17 && supplies.UsedSlots == 2, "Reload should leave both older stacks intact.");
        string incoming;
        if (excess == SteamEngineSlot.Coal) incoming = GiveWater(world);
        else {
            Give(world, Water.Empty, 2);
            Give(world, SteamEngineSlot.Coal, 1);
            incoming = SteamEngineSlot.Coal;
        }
        Require(world.Transfer(world.Backpack, supplies, incoming, 1) == 0 && supplies[excess] == 17,
            "Trying the blocked slot must leave the existing supplies intact.");
        Require(world.Transfer(supplies, world.Backpack, excess, 5) == 5, "The old stock above the limit should come back into the backpack.");
        Require(world.Transfer(world.Backpack, supplies, incoming, 1) == 1 && supplies[excess] == 12 && supplies.UsedSlots == 2,
            "The remaining stack should consolidate so the other slot can load immediately.");
    }

    private static void CheckSteamPressMakesTheFourAnvilRecipesInHalfTheTime(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(24, 22));
        world.Player = anvil.Pos + Vector2.Down;
        Give(world, "steel_hammer");
        Require(world.SlotTool(anvil, "steel_hammer"), "The manual Anvil should accept its usual hammer.");
        world.Player = new Vector2(26, 29);
        Give(world, data.Buildings[ThingKind.SteamPress].Cost);
        LearnSteamTechnology(world);
        Require(!MapBuilding.Available(world).Any(plan => plan.Kind == ThingKind.SteamPress)
            && world.Construction.Build(ThingKind.SteamPress, new Vector2(26, 26)) == null,
            "The press should follow the settlement's first completed Steam engine.");
        Give(world, SteamEngines.Item);
        Achieve(world, SteamEngines.Item);
        Require(MapBuilding.Available(world).Any(plan => plan.Kind == ThingKind.SteamPress),
            "The first completed Steam engine should put the press plan on the Recipe map.");
        var press = BuildSteamPress(world);
        FitSteamEngine(world, press);
        SupplySteamPress(world, press, coal: 3, water: 3);
        Require(world.RecipesAt(press).ToHashSet().SetEquals(["steel_parts", "steel_sheet", "tin_sheet", "steel_pipe"]),
            "The Steam press should offer all four normal Anvil recipes.");
        foreach (var (recipe, input, amount, manualSeconds, steamSeconds) in (ReadOnlySpan<(string, string, int, float, float)>)[
            ("steel_parts", "steel_bar", 1, 2.78f, 1.39f), ("steel_sheet", "steel_bar", 2, 2.78f, 1.39f),
            ("tin_sheet", "tin_bar", 2, 2.78f, 1.39f), ("steel_pipe", "steel_bar", 1, 5.56f, 2.78f)]) {
            world.Player = anvil.Pos + Vector2.Down;
            float manual = TimeAnOccupiedBatch(world, anvil, recipe, input, amount);
            world.Player = SteamPresses.Stand(press);
            float steam = TimeAnOccupiedBatch(world, press, recipe, input, amount);
            GD.Print($"Steam press comparison {recipe}: manual {manual:F3} s, powered {steam:F3} s");
            Require(Math.Abs(manual - manualSeconds) < .02f && Math.Abs(steam - steamSeconds) < .02f,
                $"Expected {recipe} at {manualSeconds:F2} s manual and {steamSeconds:F2} s powered, got {manual:F3} and {steam:F3}.");
        }
    }

    private static void CheckThePressWaitsForEngineWaterCoalAndOperator(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26));
        world.Player = SteamPresses.Stand(press);
        var state = press.SteamPress!;
        Give(world, "steel_bar", 4);
        world.QueueBatch(press, "steel_pipe", 4);
        SupplySteamPress(world, press, coal: 1, water: 0);
        SafeTick(world, .25f);
        Require(!press.Processing && press.Inventory["steel_bar"] == 4, "An empty fitting should leave every input untouched.");
        Give(world, SteamEngines.Item);
        FitSteamEngine(world, press);
        SafeTick(world, .25f);
        Require(!press.Processing && state.Supplies[SteamEngineSlot.Coal] == 1 && !world.Reached(SteamPresses.FirstBatch),
            "Missing water should spend no Coal, make no progress and record no successful batch.");
        SupplySteamPress(world, press, coal: 0, water: 3);
        SafeTick(world, .4f);
        world.Player += Vector2.Down;
        (float progress, double coal, double water) = (press.Progress, state.Engine.CoalLeft, state.Engine.WaterLeft);
        SafeTick(world, .6f);
        Require(progress > 0 && press.Progress == progress && state.Engine.CoalLeft == coal && state.Engine.WaterLeft == water,
            "Stepping away should hold both work and supplies.");
        world.Player = SteamPresses.Stand(press);
        SafeTick(world, 8);
        Require(press.Inventory["steel_pipe"] == 2 && press.Making == "steel_pipe" && press.Progress > 0 && state.Engine.CoalLeft == 0
            && state.Supplies[Water.Liquid] == 2 && world.Reached(SteamPresses.FirstBatch),
            "One Coal should finish two pipes and pause a third while water remains. Only a successful batch marks the milestone.");
        SupplySteamPress(world, press, coal: 1, water: 0);
        SafeTick(world, 3, until: () => press.Inventory["steel_pipe"] == 3);
        Require(press.Inventory["steel_pipe"] == 3, "Adding Coal should finish the held pipe.");
        world.SteamPresses.SetEngine(press, install: false);
        Require(!state.Engine.Installed && world.Backpack[SteamEngines.Item] == 1, "Removing the engine should return the same unit.");
    }

    private static void CheckAWorkerPicksUpTheSavedPressBatch(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26));
        world.Player = SteamPresses.Stand(press);
        Give(world, SteamEngines.Item);
        FitSteamEngine(world, press);
        SupplySteamPress(world, press, coal: 1, water: 1);
        Give(world, "steel_bar");
        world.QueueBatch(press, "steel_pipe");
        SafeTick(world, 1);
        int id = press.Id;
        var engine = press.SteamPress!.Engine;
        float progress = press.Progress;
        world.Deserialize(world.Serialize());
        press = world.Find(id)!;
        var restored = press.SteamPress!;
        Require(press.Progress == progress && press.Processing && restored.Engine.CoalLeft == engine.CoalLeft
            && restored.Engine.WaterLeft == engine.WaterLeft && restored.Engine.Installed && restored.Operator == 0 && press.Inventory["steel_bar"] == 0,
            "Reload should preserve the batch and charged fractions, with no actor operating on the load boundary.");
        world.Player = press.Pos + Vector2.Down * 4;
        var worker = AddWorker(world, world.Player);
        world.SetDuty(worker, press, JobKind.Produce, true);
        SafeTick(world, 6, until: () => press.Inventory["steel_pipe"] == 1);
        Require(press.Inventory["steel_pipe"] == 1 && world.Reached(SteamPresses.FirstBatch),
            "A worker assigned Produce should walk over and finish the saved batch with what it already holds.");
        world.Deserialize(world.Serialize());
        Require(world.Reached(SteamPresses.FirstBatch), "The first successful Steam press batch should survive reloading.");
    }

    private static void CheckPressOnlyRecipesUseNormalProduction() {
        const string recipe = "test_press_fitting";
        var data = GameData.Create();
        data.Recipes.Add(recipe, new RecipeDef {
            Name = "Test press fitting",
            Group = RecipeGroup.Materials,
            Station = ThingKind.SteamPress,
            Inputs = new() { ["steel_sheet"] = 1 },
            Output = "steel_parts",
            Seconds = 5
        });
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26));
        var anvil = world.Add(ThingKind.Anvil, new Vector2(24, 26));
        world.Player = SteamPresses.Stand(press);
        Give(world, SteamEngines.Item);
        FitSteamEngine(world, press);
        SupplySteamPress(world, press, coal: 1, water: 1);
        Give(world, "steel_sheet");
        world.QueueBatch(anvil, recipe);
        Require(anvil.Batches == 0 && world.RecipesAt(press).Contains(recipe), "A dedicated press recipe should be offered only by the Steam press.");
        world.QueueBatch(press, recipe);
        SafeTick(world, 2, until: () => press.Inventory["steel_parts"] == 1);
        Require(press.Inventory["steel_parts"] == 1 && press.Inventory["steel_sheet"] == 0,
            "A dedicated press recipe should shape its input through the standard queue and output slots.");
    }

    private static void CheckAQuarterTurnedPressKeepsItsWorkSpotReachable(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26), rotation: Mathf.Pi / 2);
        var search = new WalkSearch(world);
        var front = press.ToWorld(Vector2.Down * 2.5f);
        var back = press.ToWorld(Vector2.Up * 2.5f);
        var stand = SteamPresses.Stand(press);
        const LedgeRule ledges = LedgeRule.Person;
        Require(world.CanStand(stand) && search.DirectlyOpen(front, stand, ledges),
            "The route to the handles should end outside the rotated foundation.");
        Require(!search.DirectlyOpen(back, stand, ledges), "A straight leg from behind the press should hit the foundation.");
    }

    private static void CheckTheSteamPressWorkingTickAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26));
        world.Player = SteamPresses.Stand(press);
        Give(world, SteamEngines.Item);
        FitSteamEngine(world, press);
        SupplySteamPress(world, press, coal: 1, water: 1);
        Give(world, "steel_bar");
        world.QueueBatch(press, "steel_pipe");
        AllocationChecks.Check("tick: operating a Steam press", () => world.Tick(.02f), warmup: 50, runs: 60);
        Require(press.Processing && press.Progress > 6, "The allocation sample should cover a working press throughout.");
    }

    private static void CheckTheSteamPressModelFitsTheStationCeiling() {
        var press = new SteamPressProp(installed: true);
        int triangles = ModelSteps.Triangles(press.Root);
        press.Root.Free();
        Require(triangles <= 2500, $"The Steam press with its engine and workpiece uses {triangles} triangles.");
    }
}
