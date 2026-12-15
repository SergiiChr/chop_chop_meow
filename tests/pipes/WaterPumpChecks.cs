using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

public static class WaterPumpChecks {
    public static void Run(GameData data) {
        Test(CheckRepeatedStrokesRaiseTheFlowToFiveLitersPerSecond, data);
        Test(CheckFullPressureRunsDownInTenSeconds, data);
        Test(CheckAWorkerPumpsFromTheBank, data);
        Test(CheckAPumpOperatorReturnsToHigherPriorityWork, data);
        Test(CheckASteamEnginePressurizesTheLine, data);
        Test(CheckASavedSteamPumpStopsAndResumesAsSupplied, data);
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
