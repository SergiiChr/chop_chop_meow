using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class SawmillSteps {
    internal static readonly Vector2 Clearing = new(26, 26);

    internal static Thing BuildMill(World world, float turn = 0) {
        SteamEngineSteps.LearnSteamTechnology(world);
        Give(world, world.Data.Buildings[ThingKind.Sawmill].Cost);
        world.Player = Clearing + Vector2.Down * 4.7f;
        var mill = world.Construction.Build(ThingKind.Sawmill, Clearing, turn);
        Require(mill != null, "The Sawmill should fit on dry, open ground after reading Steam technology.");
        return mill!;
    }

    internal static void Stock(World world, Thing mill, int water) {
        world.Player = mill.Pos + Vector2.Down * 3;
        Give(world, SteamEngines.Item);
        world.Sawmill.FitEngine(mill, true);
        Require(mill.Sawmill!.Engine.Installed && world.Backpack[SteamEngines.Item] == 0, "The fitted engine should leave the backpack.");
        Give(world, "coal", 1);
        Require(world.LoadInput(mill, "coal", 1) == 1 && world.LoadInput(mill, GiveWater(world, water), 1) == 1 && mill.Inventory[Water.Liquid] == water,
            "The Sawmill should take Coal and water from a bottle.");
    }

    internal static Thing PlaceLog(World world, Thing mill) =>
        world.Add(ThingKind.Log, mill.ToWorld(new Vector2(-2, 5)), 21, mill.Rotation + Mathf.Pi / 2);

    internal static (Worker First, Worker Second) PlaceCarriers(World world, Thing log) {
        var end = Vector2.FromAngle(log.Rotation) * 1.77f;
        return (AddWorker(world, log.Pos - end), AddWorker(world, log.Pos + end));
    }

    internal static void Deliver(World world, Thing mill, Thing log) {
        Require(world.HeavyCarry.Start(log, mill.Pos, false, mill), "Two workers should accept the Log delivery.");
        Work(world, 2, () => log.HeavyCarried);
        Require(log.HeavyCarried, "Both carriers should lift the same Log.");
        Work(world, 14, () => log.HeavyOrderBy == 0);
        Require(world.Find(log.Id) == null && mill.Sawmill?.LogWood == 21,
            $"The Log should arrive at the rotated skids, turn to the track and occupy the Sawmill once. It stopped at {log.Pos}, rotation {log.Rotation:0.00}.");
    }

    internal static void ChooseRisk(Thing mill, bool kickback) {
        while (Sawmill.RisksKickback(mill.Id, mill.BatchNumber + 1) != kickback) mill.BatchNumber++;
    }
}
