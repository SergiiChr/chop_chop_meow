using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class SteamCarSteps {
    internal static Thing StartCar(World world) {
        var workshop = WorkshopSteps.BuildWorkshop(world);
        SteamEngineSteps.LearnSteamTechnology(world);
        world.Player = Workshops.Stand(workshop, SteamCarAssembly.Project);
        world.Workshops.StartOrder(workshop, SteamCarAssembly.Project);
        Require(workshop.WorkshopWork is { Project: SteamCarAssembly.Project, Step: 0 }, "The Steam car order should start with the frame.");
        return workshop;
    }

    internal static void FinishCarStep(World world, Thing workshop, int step) {
        world.Workshops.Operate(workshop, SteamCarAssembly.Project, step);
        SafeTick(world, 9, until: () => workshop.WorkshopWork?.Step != step);
        Require(workshop.WorkshopWork?.Step != step, $"The Steam car should finish Workshop step {step}.");
    }

    internal static Thing BuildCar(World world) {
        var workshop = StartCar(world);
        WorkshopSteps.Deliver(world, workshop, "steel_parts", 10);
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 4);
        WorkshopSteps.Deliver(world, workshop, "planks", 8);
        WorkshopSteps.Deliver(world, workshop, SteamEngines.Item, 1);
        for (int step = 0; step <= 3; step++) FinishCarStep(world, workshop, step);
        var car = world.ThingsOf(ThingKind.SteamCar)[0];
        world.Player = car.Pos + Vector2.Left * 1.4f;
        return car;
    }

    internal static void SupplyCar(World world, Thing car, int coal, int water) {
        var state = car.SteamCar!;
        if (coal > 0) {
            Give(world, SteamEngineSlot.Coal, coal);
            Require(world.Transfer(world.Backpack, state.CoalBunker, SteamEngineSlot.Coal, coal) == coal, "The Coal should reach the bunker.");
        }
        if (water > 0) {
            string bottle = GiveWater(world, water);
            Require(world.Transfer(world.Backpack, state.WaterTank, bottle, 1) > 0 && state.WaterTank[Water.Liquid] >= water,
                "The bottle should pour its water into the tank.");
        }
    }
}
