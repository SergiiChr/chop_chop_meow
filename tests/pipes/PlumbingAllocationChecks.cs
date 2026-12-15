using ChopChopMeow;
using Godot;
using static Checks;
using static PlumbingSteps;
using static SetupSteps;
using static WorldSteps;

public static class PlumbingAllocationChecks {
    public static void CheckSteamPumpingStaysWithinAllocationBudget(GameData data) {
        var (world, pump, tank) = PumpAndBarrel(data);
        world.Player = pump.Pos + Vector2.Down;
        Give(world, SteamEngines.Item, 1);
        Give(world, SteamEngineSlot.Coal, 2);
        Require(world.SlotTool(pump, SteamEngines.Item), "The Water pump should take the engine for the allocation check.");
        world.Transfer(world.Backpack, pump.Inventory, SteamEngineSlot.Coal, 2);
        world.Transfer(world.Backpack, pump.Inventory, GiveWater(world), 1);
        // The receiving tank makes its inventory and filters on the first delivery.
        SafeTick(world, 8, step: 1 / 60f, until: () => tank.Inventory[Water.Liquid] > 0);
        Require(tank.Inventory[Water.Liquid] > 0, "The tank should have received its first liter before the allocation check.");
        AllocationChecks.Check("tick: pumping under steam", () => {
            world.Tick(1 / 60f); Fed(world);
            if (tank.Inventory[Water.Liquid] > 2) tank.Inventory.Remove(Water.Liquid, 1);
        }, warmup: 180);
        Require(tank.ReceivingWater && pump.FlowRate == 5, "The engine should still be pumping at full pressure at the end of the run.");
    }

    public static void CheckPumpingIntoTwoBarrelsStaysWithinAllocationBudget(GameData data) {
        var (plumbed, pump, tank) = PumpAndBarrel(data);
        var branch = ExtendSouth(plumbed, ThingKind.Barrel);
        PumpFully(plumbed, pump);
        int tick = 0;
        // Drawing from both tanks keeps water flowing past the junction throughout the measured ticks.
        AllocationChecks.Check("tick: pumping into two barrels", () => {
            if (tick++ % 60 == 0) WaterPumps.Stroke(pump);
            plumbed.Tick(1 / 60f); Fed(plumbed);
            if (tank.Inventory[Water.Liquid] > 2) tank.Inventory.Remove(Water.Liquid, 1);
            if (branch.Inventory[Water.Liquid] > 2) branch.Inventory.Remove(Water.Liquid, 1);
        }, warmup: 180);
        Require(tank.ReceivingWater && branch.ReceivingWater, "Both tanks should still receive water after the measured ticks.");
    }
}
