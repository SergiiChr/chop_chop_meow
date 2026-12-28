using Godot;

namespace ChopChopMeow;

/// <summary>A clearing with room to place the station and carry a whole Log to it in the exported game.</summary>
internal static class SawingStationReview {
    internal static void Show(World world, WorldView view, SidePanel panel, string scene) {
        var at = Terrain.Spawn + new Vector2(1, -4);
        world.S.Time = world.Data.DaySeconds * .32f;
        world.S.Things.RemoveAll(t => t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 115);
        world.S.Workers.Clear();
        var stock = at + new Vector2(4.75f, -1.2f);
        world.Player = stock + Vector2.Left * 1.3f;
        var log = world.Add(ThingKind.Log, stock, 21, Mathf.Pi / 2);
        var first = new Worker { Id = world.S.NextId++, Name = "Hazel", Pos = stock + Vector2.Up * 1.9f };
        var second = new Worker { Id = world.S.NextId++, Name = "Rowan", Pos = stock + Vector2.Down * 1.9f };
        world.S.Workers.Add(first);
        world.S.Workers.Add(second);
        world.SawingStation.Preview = true;
        world.Look();
        panel.Close();
        view.Zoom = Launch.Number("--zoom", 1.4f);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", view.CameraPitch ?? 30);
        view.CameraOn = at + Vector2.Right * 1.1f;
        if (scene == "place") return;
        if (world.Construction.Build(ThingKind.SawingStation, at) is not Thing station) return;
        if (scene != "manual") {
            world.SetDuty(first, station, JobKind.Saw, true);
            world.SetDuty(second, station, JobKind.Saw, true);
            world.HeavyCarry.Start(log, station.Pos, false, station);
        }
        if (Launch.Has("--panel")) panel.Select(station);
    }
}
