using Godot;

namespace ChopChopMeow;

/// <summary>A staged full Log, fitted engine and crew for reviewing the actual carry, feed and cut in the export.</summary>
internal sealed partial class SawmillReview(World world, WorldView view, SidePanel panel, Control ui, string mode) : Node {
    private Thing mill = null!;
    private Thing log = null!;
    private bool arrived;

    public override void _Ready() {
        var at = Terrain.Spawn + new Vector2(1, -5);
        float rotation = Launch.Number("--sawmill-turn", 0) * Mathf.Pi / 2;
        world.S.Time = world.Data.DaySeconds * .22f;
        world.S.Things.RemoveAll(t => t.Kind != ThingKind.Water && !t.IsPage && t.Pos.DistanceSquaredTo(at) < 125);
        world.S.Workers.Clear();
        world.S.Milestones.Add("assigned");
        world.Player = at + new Vector2(-.8f, 6.5f).Rotated(rotation);
        mill = world.Add(ThingKind.Sawmill, at, rotation: rotation);
        bool risky = mode is "kickback" or "skilled";
        while (Sawmill.RisksKickback(mill.Id, mill.BatchNumber + 1) != risky) mill.BatchNumber++;

        world.S.Backpack.Add(SteamEngines.Item, 1);
        world.Sawmill.FitEngine(mill, true);
        mill.Inventory.Add(Sawmill.Coal, 1);
        mill.Inventory.Add(Water.Liquid, 2);
        log = world.Add(ThingKind.Log, mill.ToWorld(new Vector2(-2.05f, 4.05f)), 21, rotation + Mathf.Pi / 6);
        var span = Vector2.FromAngle(log.Rotation) * HeavyLoad.Of(ThingKind.Log)!.Value.CarrierDistance;
        AddWorker("Hazel", log.Pos - span);
        AddWorker("Ash", log.Pos + span);
        view.Zoom = Launch.Number("--zoom", 2.05f);
        view.CameraOn = mill.ToWorld(new Vector2(0, 1.25f));
        view.CameraPitch = Launch.Number("--camera-pitch", 39);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Has("--panel")) panel.Select(mill); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Hide();
        world.Look();
        GetTree().CreateTimer(1).Timeout += () => {
            if (!world.HeavyCarry.Start(log, mill.Pos, false, mill)) GD.PushError("The Sawmill review crew could not take the Log.");
        };
    }

    public override void _Process(double delta) {
        if (arrived || world.Find(log.Id) != null || mill.Sawmill!.LogWood == 0) return;
        arrived = true;
        var worker = AddWorker("Rowan", mill.ToWorld(SawmillSite.Stand + new Vector2(.36f, .30f)),
            mode == "skilled" ? WorkerTier.Skilled : WorkerTier.Base);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
    }

    private Worker AddWorker(string name, Vector2 at, WorkerTier tier = WorkerTier.Base) {
        var worker = new Worker { Id = world.S.NextId++, Name = name, Pos = at, Tier = tier };
        world.S.Workers.Add(worker);
        return worker;
    }
}
