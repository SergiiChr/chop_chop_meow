using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SteelPipeSteps;
using static WorldSteps;

public static class WaterPumpChecks {
    public static void Run(GameData data) {
        Test(CheckRepeatedStrokesRaiseTheFlowToFiveLitersPerSecond, data);
        Test(CheckFullPressureRunsDownInTenSeconds, data);
        Test(CheckAWorkerPumpsFromTheBank, data);
        Test(CheckAPumpOperatorReturnsToHigherPriorityWork, data);
        Test(CheckASteamEnginePressurizesTheLine, data);
        Test(CheckSteamPumpsThroughInsulationWithSolidIceOrAnOpenHole, data);
        Test(CheckAWorkerCanUseTheHandLeverUnderSteam, data);
        Test(CheckASavedSteamPumpStopsAndResumesAsSupplied, data);
        Test(CheckRefittingResumesWithTheRemainingCharges, data);
        Test(CheckAPumpReturnsItsEngine, data);
    }

    private static void CheckASteamEnginePressurizesTheLine(GameData data) {
        var (world, pump, barrel) = PlumbingSteps.PumpAndBarrel(data);
        world.Player = pump.Pos + Vector2.Down;
        Give(world, SteamEngines.Item, 1);
        Require(world.SlotTool(pump, SteamEngines.Item), "The Water pump should accept one Steam engine.");
        Give(world, SteamEngineSlot.Coal, 2);
        Require(world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 2) == 2, "The pump should accept Coal.");
        string bottle = GiveWater(world, 2);
        Require(world.Transfer(world.Backpack, pump.Inventory, bottle, 1) == 1 && pump.Inventory[Water.Liquid] == 2
            && world.Backpack[Water.Empty] == 1, "A filled bottle should pour water into the pump and stay in the backpack.");

        world.Tick(6);
        Require(pump.FlowRate > 0 && world.PipeReading(PlumbingSteps.EastTankTile).FlowRate > 0 && barrel.Inventory[Water.Liquid] > 0,
            "The engine should build pressure, fill the line and deliver water without a hand stroke.");
    }

    private static void CheckSteamPumpsThroughInsulationWithSolidIceOrAnOpenHole(GameData data) {
        var world = EmptyWorld(data);
        var shore = Terrain.WaterPoint(Terrain.Lake + Vector2.Up);
        var intake = Terrain.TileAt(shore + Vector2.Down * 1.1f);
        var fork = intake + Vector2I.Up * 2;
        var bare = fork + Vector2I.Right;
        var outlet = fork + Vector2I.Up;
        world.Player = (Vector2)intake + World.BellowsStand;
        Give(world, data.Buildings[ThingKind.Pump].Cost);
        var pump = world.Construction.Build(ThingKind.Pump, intake);
        Require(pump != null, "The Water pump should build in the open shallows before winter.");
        var barrel = world.Add(ThingKind.Barrel, outlet);
        PlumbingSteps.InstallPlumbing(world, barrel);
        foreach (var tile in new[] { intake, intake + Vector2I.Up, fork, outlet }) {
            LayPipe(world, tile, Mathf.Pi / 2, tile == fork ? PipeShape.Cross : PipeShape.Straight);
            world.SteelPipes.Insulate(tile);
        }
        LayPipe(world, bare);

        SkipClock(world, 93 * data.DaySeconds - world.Time);
        Require(world.LakeIce.Covered(pump.Pos) && !world.LakeIce.IsOpenHole(pump.Pos), "The same intake should start under unbroken winter ice.");
        world.Player = pump.ToWorld(World.BellowsStand);
        Give(world, SteamEngines.Item, 1);
        Require(world.SlotTool(pump, SteamEngines.Item), "The existing Water pump should take a Steam engine in winter.");
        Give(world, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, GiveWater(world), 1);
        SafeTick(world, 7);
        int received = barrel.Inventory[Water.Liquid];
        Require(received > 0 && world.SteelPipes.Insulated(intake) && world.PipeReading(outlet) is { Liters: 1, FlowRate: > 0 },
            "Steam should draw water under solid ice and send it through the protected run to the barrel.");
        Require(world.SteelPipes.Broken(bare) && world.PipeReading(bare) == (0, 0), "The bare branch should burst on receiving water.");

        world.Player = (Vector2)intake + Vector2.Up;
        FishingRodSteps.BreakIceOverSchool(world, pump.Pos);
        SafeTick(world, 2);
        Require(world.LakeIce.IsOpenHole(pump.Pos) && barrel.Inventory[Water.Liquid] > received && world.PipeReading(outlet).FlowRate > 0,
            "Breaking the ice above the same intake should let the pump keep feeding the insulated line.");
    }

    private static void CheckAWorkerCanUseTheHandLeverUnderSteam(GameData data) {
        var world = WorkDay(data);
        var shore = Terrain.WaterPoint(Terrain.Lake + Vector2.Up);
        var pump = world.Add(ThingKind.Pump, Terrain.TileAt(shore + Vector2.Down * 1.1f));
        world.Player = pump.ToWorld(World.BellowsStand) + Vector2.Up;
        Give(world, SteamEngines.Item, 1);
        Require(world.SlotTool(pump, SteamEngines.Item), "The worker should get a Water pump with its Steam engine fitted.");
        Give(world, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, GiveWater(world, 1), 1);
        var worker = AddWorker(world, pump.ToWorld(World.BellowsStand));
        world.Assign(worker, pump);
        SafeTick(world, 3);
        Require(worker.WorkState == WorkerWorkState.Pumping && pump.Rounds > 0 && pump.FlowRate > 1.5f,
            "The worker should finish hand strokes and build pressure faster than steam alone.");
    }

    private static void CheckASavedSteamPumpStopsAndResumesAsSupplied(GameData data) {
        var (world, pump, _) = PlumbingSteps.PumpAndBarrel(data);
        world.Player = pump.Pos + Vector2.Down;
        Give(world, SteamEngines.Item, 1);
        Require(world.SlotTool(pump, SteamEngines.Item), "The engine should fit before taking the save.");
        Give(world, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, GiveWater(world, 1), 1);
        world.Tick(3);
        string save = world.Serialize();

        world.UnslotTool(pump, SteamEngines.Item);
        world.Tick(3);
        Require(pump.FlowRate == 0 && world.Backpack[SteamEngines.Item] == 1, "Removing the engine should leave only pressure that can bleed away.");
        world.Deserialize(save);
        pump = world.Find(pump.Id)!;
        Require(pump.FlowRate == 1.5f && world.Backpack[SteamEngines.Item] == 0, "Loading should restore the fitted engine and its pressure.");
        world.Tick(5);
        Require(pump.FlowRate == 4, "The fraction of a liter left after loading should drive exactly five more seconds of steam.");
        world.Tick(8);
        Require(pump.FlowRate == 0 && pump.Inventory[Water.Liquid] == 0, "Connected pipes must never refill the engine after its manually loaded water runs out.");

        world.Pump(pump);
        Require(pump.FlowRate == .5f, "The hand lever should still work with the engine out of water.");
        world.Transfer(world.Backpack, pump.Inventory, GiveWater(world, 2), 1);
        world.Tick(8);
        Require(pump.FlowRate == 4.5f, "Refilling water should restart the engine for the remaining eight seconds of Coal.");
        world.Tick(9);
        Require(pump.FlowRate == 0, "Pressure should fall to zero when the Coal runs out, even with water remaining.");
        Give(world, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 1);
        world.Tick(2);
        Require(pump.FlowRate == 1, "Adding Coal should restart the pump using the water it still holds.");
    }

    private static void CheckRefittingResumesWithTheRemainingCharges(GameData data) {
        var world = EmptyWorld(data);
        var pump = world.Add(ThingKind.Pump, world.Player + Vector2.Right);
        Give(world, SteamEngines.Item, 1);
        Require(world.SlotTool(pump, SteamEngines.Item), "The engine should fit.");
        Give(world, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 1);
        world.Transfer(world.Backpack, pump.Inventory, GiveWater(world, 1), 1);
        world.Tick(3);
        world.UnslotTool(pump, SteamEngines.Item);
        world.Tick(6);
        Require(pump.FlowRate == 0, "Removing the engine should let pressure fall all the way to zero.");

        Require(world.SlotTool(pump, SteamEngines.Item), "The engine should fit again with only the partial charges left.");
        world.Tick(5);
        Require(pump.FlowRate == 2.5f, "The partial water charge should still drive the engine for exactly five seconds.");
        world.Tick(5);
        Require(pump.FlowRate == 0, "The pressure should fall after the remainder runs out.");
    }

    private static void CheckAPumpReturnsItsEngine(GameData data) {
        var world = EmptyWorld(data);
        var pump = world.Add(ThingKind.Pump, world.Player + Vector2.Right);
        Give(world, SteamEngines.Item, 2);
        Require(world.SlotTool(pump, SteamEngines.Item) && !world.SlotTool(pump, SteamEngines.Item) && world.Backpack[SteamEngines.Item] == 1,
            "A second fitting should leave the spare Steam engine in the backpack.");
        world.UnslotTool(pump, SteamEngines.Item);
        world.UnslotTool(pump, SteamEngines.Item);
        Require(world.Backpack[SteamEngines.Item] == 2, "An engine should only return to the backpack once when removed.");
        world.Pump(pump);
        Require(pump.FlowRate == .5f, "The hand lever should build pressure again after the engine is removed.");
        world.Tick(1);
        Require(world.SlotTool(pump, SteamEngines.Item) && world.Construction.Dismantle(pump) && world.Backpack[SteamEngines.Item] == 2,
            "Taking down the Water pump should return its fitted Steam engine with the building materials.");
    }

    private static void CheckFullPressureRunsDownInTenSeconds(GameData data) {
        var world = EmptyWorld(data);
        var pump = world.Add(ThingKind.Pump, world.Player + Vector2.Right);
        for (int i = 0; i < 10; i++) { world.Pump(pump); world.Tick(1); }
        Require(pump.Pressure == 100, "Ten consecutive handle strokes should reach full pressure.");
        world.Tick(5);
        Require(pump.Pressure == 50 && pump.FlowRate == 2.5f, "Five seconds after the operator stops, flow should halve.");
        world.Tick(5);
        Require(pump.Pressure == 0 && pump.FlowRate == 0, "Ten seconds after the operator stops, the pump should stop supplying water.");
    }

    private static void CheckAWorkerPumpsFromTheBank(GameData data) {
        var world = WorkDay(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up * 25);
        var intake = Terrain.TileAt(bank + Vector2.Down * 1.1f);
        world.Player = (Vector2)intake + new Vector2(0, -3);
        Give(world, "steel_bar", 4); Give(world, "stone", 10); Give(world, "wood_parts", 4);
        Require(world.Construction.Build(ThingKind.Pump, world.Player + Vector2.Up * 2) == null,
            "A pump on dry land must be refused without spending the materials.");
        Require(world.Construction.Build(ThingKind.Pump, intake, Mathf.Pi) == null,
            "The operator needs a dry spot to work the handle.");
        var pump = world.Construction.Build(ThingKind.Pump, intake);
        Require(pump != null, "A pump should go into shallow water with its handle on the bank.");
        Require(world.Backpack["steel_bar"] == 0 && world.Backpack["stone"] == 0 && world.Backpack["wood_parts"] == 0,
            "A pump should take four steel bars, ten stone and four wooden parts.");
        var worker = AddWorker(world, (Vector2)intake + World.BellowsStand);
        world.Assign(worker, pump);
        SafeTick(world, 12);
        Require(worker.WorkState == WorkerWorkState.Pumping && pump.Pressure == 100 && pump.FlowRate == 5,
            "An assigned worker should reach the handle on dry land and pump to 5 L/s.");
    }

    private static void CheckAPumpOperatorReturnsToHigherPriorityWork(GameData data) {
        var world = WorkDay(data);
        var shore = Terrain.WaterPoint(Terrain.Lake + Vector2.Up * 25);
        var pump = world.Add(ThingKind.Pump, Terrain.TileAt(shore + Vector2.Down * 1.1f));
        var anvil = world.Add(ThingKind.Anvil, pump.ToWorld(World.BellowsStand) + Vector2.Up * 3);
        SlotPlainestTools(world, anvil);
        world.SetRecipe(anvil, "steel_parts");
        var operatorAtBank = AddWorker(world, pump.ToWorld(World.BellowsStand));
        world.SetDuty(operatorAtBank, anvil, JobKind.Produce, true);
        world.SetDuty(operatorAtBank, pump, JobKind.Pump, true);
        Work(world, 5, () => pump.Pressure > 0);
        Require(pump.Pressure > 0, "With the anvil empty, the worker should take their next job at the pump.");
        anvil.Inventory.Add("steel_bar", 1);
        Work(world, 15, () => anvil.Inventory["steel_parts"] > 0);
        Require(anvil.Inventory["steel_parts"] == 1, "After a stroke the worker should return to the ready anvil.");
    }

    private static void CheckRepeatedStrokesRaiseTheFlowToFiveLitersPerSecond(GameData data) {
        var world = EmptyWorld(data);
        var pump = world.Add(ThingKind.Pump, world.Player + Vector2.Right);
        for (int stroke = 1; stroke <= 10; stroke++) {
            world.Pump(pump);
            Require(pump.Pressure == stroke * 10 && Mathf.IsEqualApprox(pump.FlowRate, stroke * .5f),
                $"After {stroke} strokes the gauge should read {stroke * 10}% and flow should be {stroke * .5f} L/s.");
        }
        world.Pump(pump);
        Require(pump.Pressure == 100 && pump.FlowRate == 5, "A full pump must stay at 5 L/s.");
        var distant = world.Add(ThingKind.Pump, world.Player + Vector2.Right * 12);
        world.Pump(distant);
        Require(distant.Pressure == 0, "A player must reach a pump to move its handle.");
    }
}
