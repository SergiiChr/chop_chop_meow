using ChopChopMeow;
using Godot;
using static Checks;
using static SawmillSteps;
using static SetupSteps;
using static WorldSteps;

internal static class SawmillChecks {
    internal static void Run(GameData data) {
        Test(CheckTheSawmillReservesBothCarriersAndTheOutfeed, data);
        Test(CheckTheSteamPoweredCutWaitsForWaterAndResumesAfterLoading, data);
        Test(CheckAnOrdinaryOperatorCanBeInjuredAndQualifiesForMedicalLeave, data);
        Test(CheckASkilledOperatorPreventsTheSameKickback, data);
        Test(CheckTheSawmillModelFitsTheBuildingTriangleCeiling);
        Test(CheckAHaulerStocksTheSawmillAndMovesOutThePlanks, data);
        Test(CheckThePoweredCutAllocatesNothingPerTick, data);
    }

    private static void CheckTheSawmillReservesBothCarriersAndTheOutfeed(GameData data) {
        var world = EmptyWorld(data);
        Require(!world.Construction.PlanKnown(ThingKind.Sawmill), "The Sawmill plan should wait for the Steam technology book.");
        var mill = BuildMill(world, Mathf.Pi / 2);
        var stock = data.Buildings[ThingKind.Chest].Cost;
        Give(world, stock);
        world.Player = mill.ToWorld(new Vector2(-4.14f, 2.4f));
        var intakeEnd = mill.ToWorld(new Vector2(-3.64f, 1.40f));
        Require(world.CanStandDry(intakeEnd) && world.Construction.Build(ThingKind.Chest, intakeEnd) == null && world.Backpack.Has(stock),
            "The carrier's feet should stand where another building cannot block them.");
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        var secondLog = world.Add(ThingKind.Log, log.Pos + Vector2.Down * 2, 21);
        Require(world.HeavyCarry.Start(log, mill.Pos, false, mill) && !world.HeavyCarry.Start(secondLog, mill.Pos, false, mill)
            && secondLog.HeavyOrderBy == 0, "Only one carry can reserve the intake.");
        world.HeavyCarry.Stop(log.Id);
        Deliver(world, mill, log);
        Require(!world.HeavyCarry.Start(secondLog, mill.Pos, false, mill),
            "The delivery must leave the intake closed while the first Log is in the Sawmill.");
    }

    private static void CheckTheSteamPoweredCutWaitsForWaterAndResumesAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        Stock(world, mill, water: 1);
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        var worker = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        Work(world, 10);
        var stopped = mill.Sawmill!;
        Require(stopped is { Fed: 1, Sawed: > .49 and < .51, Motion: SawmillMotion.Idle } && mill.Inventory["planks"] == 0,
            $"One liter should support half a cut and leave the Log on the carriage. Actual cut fraction {stopped.Sawed:0.000}.");
        Require(!world.Construction.Dismantle(mill), "The assembled Sawmill cannot be dismantled with a Log in it.");
        double cut = stopped.Sawed, coal = stopped.Engine.CoalLeft;
        string save = world.Serialize();
        Require(world.LoadInput(mill, GiveWater(world, 1), 1) == 1, "Adding one liter should resume the cut.");
        Work(world, 20, () => mill.Inventory["planks"] > 0);
        Require(mill.Inventory["planks"] == 20,
            $"A full Log should become twenty Wood planks. Cut {stopped.Sawed:R}, Coal {stopped.Engine.CoalLeft:R} and {mill.Inventory["coal"]}, water {stopped.Engine.WaterLeft:R} and {mill.Inventory[Water.Liquid]}, {worker.Status}.");
        world.Deserialize(save);
        mill = world.Find(mill.Id)!;
        Require(mill.Sawmill is { LogWood: 21, Engine.Installed: true } restored && restored.Sawed == cut
            && restored.Engine.CoalLeft == coal && mill.Inventory["planks"] == 0,
            "The saved Log, cut, remaining fuel and engine are restored together.");
        Require(world.LoadInput(mill, GiveWater(world, 1), 1) == 1, "The reloaded Sawmill should accept the missing water.");
        Work(world, 20, () => mill.Inventory["planks"] > 0);
        Require(mill.Sawmill?.LogWood == 0 && mill.Inventory["planks"] == 20 && world.ThingsOf(ThingKind.Log).Count == 0,
            "Finishing the saved cut should produce exactly one batch and leave no Log.");
        world.Sawmill.FitEngine(mill, false);
        Require(mill.Sawmill?.Engine.Installed == false && world.Backpack[SteamEngines.Item] == 1,
            "The stopped Sawmill returns its fitted engine.");
    }

    private static void CheckAnOrdinaryOperatorCanBeInjuredAndQualifiesForMedicalLeave(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        ChooseRisk(mill, kickback: true);
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        Stock(world, mill, water: 2);
        var worker = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Base);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        int incidents = 0;
        world.WorkerSafety.Incident += incident => {
            if (incident is { Kind: ThingKind.Sawmill, Cue: Sawmill.KickbackCue } && incident.OperatorId == worker.Id) incidents++;
        };
        Work(world, 8, () => incidents > 0);
        Require(incidents == 1 && worker.Health == 70 && mill.Sawmill?.KickbackLeft > 0 && mill.Inventory["planks"] == 0,
            "A real kickback should stop the machine and injure the ordinary operator.");
        RunUntilDusk(world);
        Require(incidents == 1 && worker.MedicalLeaveReturnDay == 5,
            "The same Log should not injure the worker again, and the 30-point injury should qualify for three full days off.");
    }

    private static void CheckASkilledOperatorPreventsTheSameKickback(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        ChooseRisk(mill, kickback: true);
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        Stock(world, mill, water: 2);
        var worker = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        int incidents = 0;
        world.WorkerSafety.Incident += _ => incidents++;
        Work(world, 9, () => mill.Inventory["planks"] == 20);
        Require(incidents == 0 && worker.Health == 100 && mill.Inventory["planks"] == 20,
            "A Skilled worker should complete the same risky cut unharmed.");
    }

    private static void CheckAHaulerStocksTheSawmillAndMovesOutThePlanks(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        Give(world, SteamEngines.Item);
        world.Sawmill.FitEngine(mill, true);
        var chest = world.Add(ThingKind.Chest, mill.ToWorld(new Vector2(3.8f, 3.2f)));
        world.SetFilter(chest, "coal", output: true, allowed: true);
        world.SetFilter(chest, Water.Empty, output: true, allowed: true);
        world.SetFilter(chest, Sawmill.Planks, output: false, allowed: true);
        Give(world, "coal");
        world.Transfer(world.Backpack, chest.Inventory, "coal", 1);
        string water = GiveWater(world, 2);
        Require(world.Transfer(world.Backpack, chest.Inventory, water, 1) == 1, "The chest should hold the bottle of water.");
        world.SetFilter(chest, water, output: true, allowed: true);
        var haul = AddWorker(world, chest.Pos + Vector2.Right);
        world.SetDuty(haul, mill, JobKind.Haul, true);
        var cutter = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(cutter, mill, JobKind.OperateSawmill, true);
        Work(world, 45, () => chest.Inventory[Sawmill.Planks] == 20);
        Require(chest.Inventory[Sawmill.Planks] == 20 && mill.Inventory[Sawmill.Planks] == 0 && mill.Sawmill?.LogWood == 0,
            $"The hauler should bring Coal and water and carry the planks to storage. At the end: {haul.Status}. {cutter.Status}.");
    }

    private static void CheckThePoweredCutAllocatesNothingPerTick(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        Stock(world, mill, water: 2);
        var worker = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        Work(world, 8, () => mill.Sawmill?.Motion == SawmillMotion.Sawing);
        Require(mill.Sawmill?.Motion == SawmillMotion.Sawing, "The fixed allocation ticks should start during powered work.");
        AllocationChecks.Check("tick: sawing a Log", () => { world.Tick(1 / 60f); Fed(world); }, warmup: 10, runs: 60);
        Require(mill.Sawmill?.Motion == SawmillMotion.Sawing, "The cut should keep running throughout the measured ticks.");
    }

    private static void CheckTheSawmillModelFitsTheBuildingTriangleCeiling() {
        var model = new SawmillProp();
        try {
            model.Warm();
            int triangles = ModelSteps.Triangles(model.Root);
            Require(triangles <= 2500, $"The stocked and fitted Sawmill has {triangles} triangles.");
        } finally { model.Root.Free(); }
    }
}
