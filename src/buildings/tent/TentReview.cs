using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A heavy-rain comparison and an isolated Repair duty fixture for the exported showcase.</summary>
internal sealed class TentReview(World world, WorldView view, SidePanel panel, Control ui) {
    public void Show(string mode) {
        if (mode is not ("build" or "roof" or "inside" or "repair")) throw new ArgumentException("Use build, roof, inside or repair for --tent-review.");
        var center = Terrain.Spawn + new Vector2(0, -3);
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Pos.DistanceTo(center) < 9);
        world.Player = center + new Vector2(0, mode is "build" or "roof" ? 2.8f : 1.58f);
        world.S.WeatherSeed = 17;
        world.S.Time = world.Weather.RainWindow(1).Start + (mode == "build" ? -6 : .1f);

        var bench = world.Add(ThingKind.Bench, center + new Vector2(-1.12f, -.65f));
        var anvil = world.Add(ThingKind.Anvil, center + new Vector2(.98f, -.66f));
        var covered = world.Add(ThingKind.Campfire, center + new Vector2(0, .82f));
        var exposed = world.Add(ThingKind.Campfire, center + new Vector2(3.2f, .82f));
        covered.Burn = exposed.Burn = world.Data.CampfireSeconds;
        foreach (var (item, count) in world.Data.Buildings[ThingKind.Tent].Cost) world.S.Backpack.Add(item, count);
        view.Zoom = Launch.Number("--zoom", 1.45f);
        world.Tick(0);
        if (mode == "build") {
            panel.Open(Page.Build);
            return;
        }

        var tent = world.Construction.Build(ThingKind.Tent, center)
            ?? throw new InvalidOperationException($"Tent showcase placement failed: {world.Construction.PlacementBlock(ThingKind.Tent, center)}");

        world.Tick(0);
        if (mode == "repair") {
            // The anvil stands in for a damaged machine. The fixture supplies work without a damage rule.
            anvil.Repair = new RepairWork { SecondsLeft = 6 };
            var rack = world.Add(ThingKind.Toolstation, center + new Vector2(3.7f, -1.8f));
            rack.Inventory.Add("steel_hammer", 1);
            var worker = new Worker { Id = world.S.NextId++, Name = "Milo", Pos = center + new Vector2(3.6f, -.5f) };
            world.S.Workers.Add(worker);
            panel.Select(anvil);
        } else if (Launch.Has("--panel")) panel.Select(tent);
        else panel.Close();

        GD.Print($"Tent review: {world.Weather.Rain} rain. Bench {world.Weather.RainAt(bench)}, anvil {world.Weather.RainAt(anvil)}, covered fire {world.Weather.RainAt(covered)}, exposed fire {world.Weather.RainAt(exposed)}.");
        view.GetTree().CreateTimer(world.Data.HourSeconds * .25f + .75f).Timeout += () =>
            GD.Print($"Tent review after 15 in-game minutes: covered fire burning={covered.Burn > 0}, exposed fire burning={exposed.Burn > 0}.");
        if (Launch.Has("--hide-ui")) ui.Hide();
    }
}
