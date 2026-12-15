using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SteamPressSteps;
using static WorldSteps;

internal static class MachineryTemperatureSteps {
    internal static Thing QueuePipes(World world) {
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26));
        world.Player = press.Pos + Vector2.Down * 2.5f;
        Give(world, SteamEngines.Item);
        FitSteamEngine(world, press);
        SupplySteamPress(world, press, coal: 5, water: 3);
        SupplySteamPress(world, press, coal: 0, water: 2);
        Give(world, "steel_bar", 9);
        world.QueueBatch(press, "steel_pipe", 9);
        Require(press.Batches == 9, "Nine pipes should wait for a Steam press operator.");
        return press;
    }

    internal static void LoadMill(World world, Thing mill) {
        // The carrier and delivery route have their own checks. Present successive Logs at the skids to check sustained production here.
        var log = world.Add(ThingKind.Log, mill.ToWorld(SawmillSite.Intake), 21, mill.Rotation);
        world.Sawmill.Receive(mill, log);
        Require(mill.Sawmill?.LogWood == 21 && world.Find(log.Id) == null, "A delivered Log should be on the loading skids.");
    }

    internal static Worker PutRepairerAtPress(World world, Thing press) {
        var rack = world.Add(ThingKind.Toolstation, press.Pos + new Vector2(0, -3));
        rack.Inventory.Add("steel_hammer", 1);
        var worker = AddWorker(world, rack.Pos + Vector2.Left * .8f);
        world.SetDuty(worker, press, JobKind.Repair, true);
        Require(World.HasDuty(worker, press.Id, JobKind.Repair), "The worker should accept Repair duty at the Steam press.");
        return worker;
    }
}
