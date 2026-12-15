using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SteamCarSteps;
using static WorldSteps;

internal static class SteamCarChecks {
    internal static void Run(GameData data) {
        Test(CheckTheWorkshopFitsTheFrameThenTheEquipmentAndEngine, data);
        Test(CheckTheCarHaulsCargoWhileItHasCoalAndWater, data);
        Test(CheckEngineSwapKeepsTheFrameEquipmentCargoAndSuppliesAfterLoading, data);
        Test(CheckTheCarStopsAtABuildingAndRestoresTheDriverAtRest, data);
        Test(CheckTheSteamCarFitsTheWorkshopEnvelope);
    }

    private static void CheckTheWorkshopFitsTheFrameThenTheEquipmentAndEngine(GameData data) {
        var world = EmptyWorld(data);
        var workshop = StartCar(world);
        WorkshopSteps.Deliver(world, workshop, "steel_parts", 10);
        WorkshopSteps.Deliver(world, workshop, "steel_sheet", 4);
        world.Workshops.Operate(workshop, SteamCarAssembly.Project, 0);
        SafeTick(world, 2);
        Require(workshop.WorkshopWork is { Step: 0, Progress: > 0 and < 1 }
            && workshop.Inventory["steel_parts"] == 4 && workshop.Inventory["steel_sheet"] == 0, "The first stage spends only the frame's materials.");
        string partlyBuilt = world.Serialize();
        FinishCarStep(world, workshop, 0);
        world.Deserialize(partlyBuilt);
        workshop = world.Find(workshop.Id)!;
        Require(workshop.WorkshopWork is { Step: 0, Progress: > 0 and < 1 }, "Loading should return the partially assembled frame.");
        FinishCarStep(world, workshop, 0);
        WorkshopSteps.Deliver(world, workshop, "planks", 8);
        FinishCarStep(world, workshop, 1);
        Require(world.ThingsOf(ThingKind.SteamCar).Count == 0 && workshop.WorkshopWork is { Step: 2, Progress: 0 },
            "The frame and equipment should stay in the bay while waiting for the Steam engine.");
        WorkshopSteps.Deliver(world, workshop, SteamEngines.Item, 1);
        FinishCarStep(world, workshop, 2);
        Require(workshop.Inventory.Count == 0, "Fitting the engine should consume the component once.");
        var guest = world.Arrive("car-exit", 2);
        guest.Pos = workshop.ToWorld(WorkshopSite.Checkout);
        world.Workshops.Operate(workshop, SteamCarAssembly.Project, 3);
        SafeTick(world, 4);
        Require(workshop.WorkshopWork is { Step: 3, Progress: 0 } && world.ThingsOf(ThingKind.SteamCar).Count == 0,
            "The finished car should wait for the guest to step out of its lane.");
        world.Depart(guest.Id);
        FinishCarStep(world, workshop, 3);
        var car = world.ThingsOf(ThingKind.SteamCar)[0];
        Require(car.Pos == new Vector2(26, 33.2f) && car.SteamCar?.Engine.Installed == true,
            "Checkout should leave one assembled car with an engine at the end of the apron.");
    }

    private static void CheckTheCarHaulsCargoWhileItHasCoalAndWater(GameData data) {
        var world = EmptyWorld(data);
        var car = BuildCar(world);
        var state = car.SteamCar!;
        Give(world, "stone", 15);
        Require(world.Transfer(world.Backpack, car.Inventory, "stone", 15) == 15, "The cargo bed should hold ordinary goods.");
        SupplyCar(world, car, coal: 1, water: 0);
        var origin = car.Pos;
        world.SteamCars.Board(car);
        world.SteamCars.Drive(car.Id, 1, 0);
        SafeTick(world, 1);
        Require(car.Pos == origin && state.CoalBunker.Count == 1, "A dry car cannot move or spend Coal.");
        world.SteamCars.Leave();
        SupplyCar(world, car, coal: 0, water: 1);
        world.SteamCars.Board(car);
        world.SteamCars.Drive(car.Id, 1, 0);
        SafeTick(world, 1);
        Require(car.Pos.Y > origin.Y + 5 && car.Inventory["stone"] == 15
            && state.WaterTank.Count == 0 && state.Engine.WaterLeft > .80, "The driver should carry cargo forward while drawing on both supplies.");
        world.SteamCars.Drive(car.Id, -1, 0);
        SafeTick(world, 6);
        var stopped = car.Pos;
        SafeTick(world, 1);
        Require(car.Pos == stopped && car.Pos.Y < origin.Y && state.Engine.WaterLeft < .001 && state.Engine.CoalLeft > .49,
            "The driver should reverse and stop when the water runs out with Coal still available.");
    }

    private static void CheckEngineSwapKeepsTheFrameEquipmentCargoAndSuppliesAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var car = BuildCar(world);
        SupplyCar(world, car, coal: 2, water: 2);
        Give(world, "planks", 8);
        Give(world, SteamEngines.Item, 1);
        Require(world.Transfer(world.Backpack, car.Inventory, "planks", 8) == 8, "The planks should be in the cargo bed.");
        world.SteamCars.Board(car);
        world.SteamCars.Drive(car.Id, 1, 0);
        SafeTick(world, .5f);
        world.SteamCars.Leave();
        var before = car.SteamCar!;
        world.SteamCars.SetEngine(car, install: false);
        Require(!before.Engine.Installed && world.Backpack[SteamEngines.Item] == 2, "Removing the engine should return it to the backpack.");
        string engineOut = world.Serialize();
        world.SteamCars.SetEngine(car, install: true);
        Require(before.Engine.Installed && world.Transfer(car.Inventory, world.Backpack, "planks", 8) == 8,
            "The running world should have changed the engine and emptied the cargo since the save.");
        world.Deserialize(engineOut);
        car = world.Find(car.Id)!;
        var restored = car.SteamCar!;
        Require(!restored.Engine.Installed && restored.Frame == SteamCarFrame.Workshop && car.Inventory["planks"] == 8
            && restored.CoalBunker.Count == 1 && restored.WaterTank.Count == 1
            && restored.Engine.CoalLeft == before.Engine.CoalLeft && restored.Engine.WaterLeft == before.Engine.WaterLeft,
            "Loading the car without its engine should restore the same frame, cargo and unused supplies.");
        world.SteamCars.SetEngine(car, install: true);
        Require(restored.Engine.Installed && world.Backpack[SteamEngines.Item] == 1 && car.Inventory["planks"] == 8
            && restored.CoalBunker.Count == 1 && restored.WaterTank.Count == 1, "A replacement engine should leave the other equipment and cargo alone.");
        Require(world.Transfer(car.Inventory, world.Backpack, "planks", 8) == 8, "The cargo should unload normally after fitting the replacement.");
    }

    private static void CheckTheCarStopsAtABuildingAndRestoresTheDriverAtRest(GameData data) {
        var world = EmptyWorld(data);
        var car = BuildCar(world);
        SupplyCar(world, car, coal: 1, water: 2);
        var obstacle = world.Add(ThingKind.Chest, car.Pos + Vector2.Down * 5);
        world.SteamCars.Board(car);
        var guest = world.Arrive("second-driver", 2);
        guest.Pos = car.Pos + Vector2.Right * 1.4f;
        world.As(guest, () => {
            world.SteamCars.Board(car);
            world.SteamCars.SetEngine(car, install: false);
        });
        Require(guest.SteamCarId == 0 && car.SteamCar!.Engine.Installed, "A neighbor cannot take the occupied seat or remove its engine.");
        world.Depart(guest.Id);
        world.SteamCars.Drive(car.Id, 1, 0);
        SafeTick(world, 2);
        var stopped = car.Pos;
        double left = car.SteamCar!.Engine.CoalLeft;
        SafeTick(world, 1);
        Require(stopped.Y < obstacle.Pos.Y - 1.8f && stopped.Y > obstacle.Pos.Y - 2.4f && car.Pos == stopped
            && car.SteamCar.Engine.CoalLeft == left, "A blocked car should stop before hitting the chest without spending more fuel.");
        string driverSeated = world.Serialize();
        world.SteamCars.Leave();
        Require(world.Me.SteamCarId == 0, "The driver should get out before loading.");
        world.Deserialize(driverSeated);
        car = world.Find(car.Id)!;
        Require(world.Me.SteamCarId == car.Id && car.Pos == stopped && world.Player.DistanceTo(stopped) < .3f,
            "Loading should restore the seated driver and parked car.");
        world.SteamCars.Drive(car.Id, -1, 1);
        SafeTick(world, .35f);
        Require(car.Pos.Y < stopped.Y - .5f && car.Rotation < -.3f, "A new input should reverse and steer after loading.");
    }

    private static void CheckTheSteamCarFitsTheWorkshopEnvelope() {
        var prop = new SteamCarProp();
        prop.Shape.Stage(SteamCarAssembly.EngineFitted, true, 5, true);
        try {
            var bounds = WorldModels.Bounds(prop.Body);
            Require(bounds.Size.X < WorkshopSite.MaxAssemblyWidth && bounds.Size.Z < WorkshopSite.MaxAssemblyLength &&
                bounds.End.Y < WorkshopSite.MaxAssemblyHeight && bounds.Position.Y >= -.001f, "The fitted car should fit the Workshop opening and sit on its wheels.");
            int triangles = ModelSteps.Triangles(prop.Root);
            Require(triangles <= 3000, $"The loaded car should fit its triangle ceiling, but has {triangles} triangles.");
        } finally {
            prop.Root.Free();
        }
    }
}
