using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static PlumbingSteps;
using static SetupSteps;
using static SteelPipeSteps;
using static WorldSteps;

internal static class WinterPipeChecks {
    public static void Run(GameData data) {
        Test(CheckWinterBurstsOnlyWaterFilledSections, data);
        Test(CheckWorkerRepairsTwoBurstsAndRestoresFlowAfterLoading, data);
    }

    private static void CheckWinterBurstsOnlyWaterFilledSections(GameData data) {
        var (world, pump, _) = PumpAndBarrel(data);
        var dry = JunctionTile + Vector2I.Down;
        var jam = PumpTile + Vector2I.Down * 3;
        LayPipe(world, dry);
        LayPipe(world, jam);
        var jamBarrel = world.Add(ThingKind.Barrel, jam);
        InstallPlumbing(world, jamBarrel);
        jamBarrel.Inventory.Add(BerryJam.Liquid, 4);
        // The fixture fits insulation directly while its source and recipe are open.
        world.SteelPipes.Insulate(PumpTile);
        SkipClock(world, 90 * data.DaySeconds - world.Time - 15);
        PumpFully(world, pump);
        world.Tick(12);
        Require(world.PipeReading(JunctionTile).Liters == 1 && world.PipeReading(EastTankTile).Liters == 1,
            "the hand pump should have left standing water in several bare pipes before the first winter dawn");
        RunUntilDawn(world);
        Require(world.Season == Season.Winter && world.SteelPipes.Laid(JunctionTile) && world.PipeReading(JunctionTile).Liters == 0
            && world.PipeReading(EastTankTile).Liters == 0 && world.SteelPipes.ConnectionMask(JunctionTile) == 0,
            "the first winter dawn should burst and disconnect wet pipes while leaving them in the ground");
        Require(world.SteelPipes.PipeAt(dry) is { Broken: false, Insulated: false } && world.PipeReading(dry).Liters == 0,
            "an empty bare pipe should stay intact");
        Require(world.SteelPipes.PipeAt(PumpTile) is { Broken: false, Insulated: true } && world.PipeReading(PumpTile).Liters == 1,
            "the insulated inlet should stay intact and full");
        Require(world.SteelPipes.PipeAt(jam) is { Broken: false } && world.PipeLiquid(jam) == BerryJam.Liquid,
            "a pipe containing jam should stay intact and keep its jam");

        var extension = PumpTile + Vector2I.Left;
        LayPipe(world, extension);
        PumpFully(world, pump);
        world.Tick(.1f);
        Require(world.SteelPipes.PipeAt(extension) is { Broken: true } && world.PipeReading(extension) == (0, 0),
            "even the part of a liter from the first winter pump stroke should burst a bare pipe");
    }

    private static void CheckWorkerRepairsTwoBurstsAndRestoresFlowAfterLoading(GameData data) {
        var (world, pump, barrel) = PumpAndBarrel(data);
        var second = EastTankTile + Vector2I.Left;
        world.SteelPipes.Insulate(PumpTile);
        world.SteelPipes.Insulate(EastTankTile);
        var rack = world.Add(ThingKind.Toolstation, JunctionTile + Vector2I.Up * 2);
        var worker = AddWorker(world, JunctionTile + Vector2I.Up);
        world.Add(ThingKind.Signpost, JunctionTile + Vector2I.Down * 4);
        Give(world, Inventory.Coins, 1000);

        PumpFully(world, pump);
        Work(world, 3);
        int received = barrel.Inventory[Water.Liquid];
        Require(received > 0, "the pump should deliver actual water to the barrel before winter");
        SkipClock(world, 90 * data.DaySeconds - world.Time);
        world.Tick(.1f);
        Require(world.SteelPipes.PipeAt(JunctionTile) is { Broken: true } && world.SteelPipes.PipeAt(second) is { Broken: true },
            "both bare pipe sections should rupture on entering winter");

        world.Player = JunctionTile + Vector2.Down;
        world.Look();
        world.SetPipeRepairDuty(worker, JunctionTile, true);
        world.SetPipeRepairDuty(worker, second, true);
        Require(World.HasPipeRepairDuty(worker, JunctionTile) && World.HasPipeRepairDuty(worker, second),
            "the same worker should keep two separate Repair duties for nearby pipe tiles");
        Work(world, 1);
        Require(world.SteelPipes.PipeAt(JunctionTile) is { Broken: true } && worker.Tool == "", "without a hammer the worker should wait");

        rack.Inventory.Add("steel_hammer", 1);
        SkipClock(world, 120 * data.DaySeconds - world.Time);
        Work(world, 12, () => worker.WorkState == WorkerWorkState.Repairing);
        Require(worker.Tool == "steel_hammer" && worker.WorkState == WorkerWorkState.Repairing,
            "the worker should fetch a hammer and reach the first pipe");
        float remaining = world.SteelPipes.PipeAt(JunctionTile)!.Value.Repair!.SecondsLeft;
        Require(remaining < world.SteelPipes.PipeAt(second)!.Value.Repair!.SecondsLeft, "the worker should do some work on the first pipe before saving");
        var saved = world.Serialize();
        world.Deserialize(saved);
        var loadedWorker = world.Workers.Single(w => w.Id == worker.Id);
        Require(world.SteelPipes.PipeAt(PumpTile) is { Insulated: true } && world.SteelPipes.PipeAt(JunctionTile)?.Repair?.SecondsLeft == remaining
            && World.HasPipeRepairDuty(loadedWorker, JunctionTile) && World.HasPipeRepairDuty(loadedWorker, second),
            "loading should restore the insulated pipe, unfinished repair, and both Repair duties");
        Work(world, 20, () => world.SteelPipes.PipeAt(second) is { Broken: false });
        Require(world.SteelPipes.PipeAt(JunctionTile) is { Broken: false } && world.SteelPipes.PipeAt(second) is { Broken: false },
            "a restored worker should finish repairs on both tiles in order");

        var loadedBarrel = world.Find(barrel.Id)!;
        received = loadedBarrel.Inventory[Water.Liquid];
        PumpFully(world, world.Find(pump.Id)!);
        Require(world.PipeReading(second).FlowRate == 5, "repairing both sections should bring the pump's pressure to the downstream pipe");
        Work(world, 4);
        Require(loadedBarrel.Inventory[Water.Liquid] > received, "the repaired pipe should deliver more water to the same barrel");
        world.Player = second + Vector2.Down;
        Require(world.Construction.TakeUpPipe(second) && !World.HasPipeRepairDuty(loadedWorker, second)
            && World.HasPipeRepairDuty(loadedWorker, JunctionTile), "taking up a pipe should remove only the duty on that tile");
    }
}
