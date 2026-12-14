using Godot;

namespace ChopChopMeow;

/// <summary>A clearing for inspecting the two loads and their grips in the exported game.</summary>
internal static class HeavyCarryReview {
    internal static void Show(World world, WorldView view, SidePanel panel, bool withPlayer, bool beam, bool grounded, bool automaton) {
        var at = Terrain.Spawn + new Vector2(1, -4);
        world.S.Time = world.Data.DaySeconds * .32f;
        world.S.Things.RemoveAll(t => t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 115);
        world.S.Workers.Clear();
        world.Player = at + (withPlayer ? Vector2.Left * 2 : new Vector2(-1, 3));
        var load = world.Add(beam ? ThingKind.SteelBeam : ThingKind.Log, at, beam ? 1 : World.TreeWood);
        Thing? actor = null;
        if (automaton) {
            actor = world.Add(ThingKind.Automaton, at + Vector2.Up * 2.3f);
            actor.Automaton!.Supplies.Add(SteamEngineSlot.Coal, 2);
            actor.Automaton.Supplies.Add(Water.Liquid, 2);
        } else {
            world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Hazel", Pos = at + Vector2.Right * 2 });
            if (!withPlayer) world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Rowan", Pos = at + Vector2.Left * 2 });
        }
        panel.Close();
        world.Look();
        view.Zoom = Launch.Number("--zoom", 1.55f);
        if (Launch.Value("--camera-pitch") != null) view.CameraPitch = Launch.Number("--camera-pitch", 45);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraOn = at + new Vector2(0, -2);
        if (grounded) {
            if (actor != null) panel.Select(actor);
            return;
        }
        var drop = at + Vector2.Up * 6;
        bool started = actor != null ? world.AutomatonHeavyCarry.Start(actor, load, drop) : world.HeavyCarry.Start(load, drop, withPlayer);
        if (!started) GD.PrintErr("Heavy carry fixture could not start its carry.");
    }
}
