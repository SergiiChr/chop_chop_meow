using Godot;

namespace ChopChopMeow;

/// <summary>A clearing for inspecting the two loads and their grips in the exported game.</summary>
internal static class HeavyCarryReview {
    internal static void Show(World world, WorldView view, SidePanel panel, bool withPlayer, bool beam, bool grounded) {
        var at = Terrain.Spawn + new Vector2(1, -4);
        world.S.Time = world.Data.DaySeconds * .32f;
        world.S.Things.RemoveAll(t => t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 115);
        world.S.Workers.Clear();
        world.Player = at + (withPlayer ? Vector2.Left * 2 : new Vector2(-1, 3));
        var load = world.Add(beam ? ThingKind.SteelBeam : ThingKind.Log, at, beam ? 1 : World.TreeWood);
        world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Hazel", Pos = at + Vector2.Right * 2 });
        if (!withPlayer) world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Rowan", Pos = at + Vector2.Left * 2 });
        panel.Close();
        world.Look();
        view.Zoom = Launch.Number("--zoom", 1.55f);
        view.CameraOn = at + new Vector2(0, -2);
        if (!grounded) world.HeavyCarry.Start(load, at + Vector2.Up * 6, withPlayer);
    }
}
