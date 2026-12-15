using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Stages fitted Sawmills in an actual shower for inspecting coverage, drying and Repair duty.</summary>
internal sealed class SawmillWeatherReview(World world, WorldView view, SidePanel panel) {
    private const int MorningHeavySeed = 1940;

    internal void Show(string mode) {
        if (mode is not ("covered" or "rain" or "drying")) throw new ArgumentException("Use covered, rain or drying for --sawmill-weather.");
        var at = new Vector2(26, 26);
        world.S.Things.RemoveAll(t => t.CaveFloor == null && !t.IsPage && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 225);
        world.S.Workers.Clear();
        world.S.Milestones.Add("assigned");
        world.S.WeatherSeed = MorningHeavySeed;
        var rain = world.Weather.RainWindow(1);
        world.S.Time = mode == "drying" ? rain.End - 63 : rain.Start + .1f;
        var mill = PlaceMill(at);

        if (mode == "covered") {
            Cover(mill);
            var south = PlaceMill(at + Vector2.Down * 5.2f);
            Cover(south);
            var north = PlaceMill(at - Vector2.Down * 5.2f);
            Cover(north);
            Advance(72);
            if (mill.Wetness != 0 || north.Wetness != 0 || south.Wetness != 0)
                throw new InvalidOperationException("Each Tent should keep its Sawmill dry through two in-game hours of heavy rain.");
        } else if (mode == "rain") {
            while (!Sawmill.RisksKickback(mill.Id, mill.BatchNumber + 1)) mill.BatchNumber++;
            var log = world.Add(ThingKind.Log, mill.ToWorld(SawmillSite.Intake), 21);
            world.Sawmill.Receive(mill, log);
            mill.Inventory.Add(Sawmill.Coal, 1);
            mill.Inventory.Add(Water.Liquid, 2);
            var stand = mill.ToWorld(SawmillSite.RepairStand);
            var rack = world.Add(ThingKind.Toolstation, stand + new Vector2(-1, -1.6f));
            rack.Inventory.Add("steel_hammer", 1);
            world.Add(ThingKind.Signpost, rack.Pos + new Vector2(-2, -2));
            Advance(58);
            world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Rowan", Pos = rack.Pos + Vector2.Left });
        } else Advance(59);

        world.Player = at + Vector2.Down * 3;
        world.Look();
        view.Zoom = Launch.Number("--zoom", mode == "covered" ? 1.2f : 1.85f);
        view.CameraOn = at + Vector2.Down * .9f;
        view.CameraPitch = Launch.Number("--camera-pitch", 44);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        panel.Select(mill);
    }

    private Thing PlaceMill(Vector2 at) {
        world.Player = at + Vector2.Down * 3;
        var mill = world.Add(ThingKind.Sawmill, at);
        world.S.Backpack.Add(SteamEngines.Item, 1);
        world.Sawmill.FitEngine(mill, true);
        if (mill.Sawmill?.Engine.Installed != true) throw new InvalidOperationException("The fixture needs a fitted Steam engine.");
        return mill;
    }

    private void Cover(Thing mill) {
        foreach (var (item, count) in world.Data.Buildings[ThingKind.Tent].Cost) world.S.Backpack.Add(item, count);
        var roof = mill.ToWorld(new Vector2(.75f, .3f));
        if (world.Construction.Build(ThingKind.Tent, roof) == null)
            throw new InvalidOperationException($"Tent cover could not be placed at {roof}.");
    }

    private void Advance(int seconds) {
        for (int i = 0; i < seconds * 4; i++) world.Tick(.25f, sleeping: true);
    }
}
