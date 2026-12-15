using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Stages working machinery near the warning temperature, or shows what a Tent covers in heavy rain.</summary>
internal sealed class MachineryTemperatureReview(World world, WorldView view, SidePanel panel) {
    private static readonly Vector2 Clearing = new(26, 26);

    internal void Show(string scene) {
        world.S.Things.RemoveAll(t => t.CaveFloor == null && !t.IsPage && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(Clearing) < 225);
        world.S.Workers.Clear();
        world.S.Milestones.Add("assigned");
        world.S.WeatherSeed = 0;
        world.S.Time = world.Data.DaySeconds * .18f;
        var machine = scene switch {
            "press" => WarmPress(),
            "sawmill" => WarmSawmill(),
            "rain" => Rain(covered: false),
            "covered" => Rain(covered: true),
            _ => throw new ArgumentException("Use press, sawmill, rain or covered for --machinery-temperature.")
        };
        world.Player = machine.Pos + Vector2.Down * 2.5f;
        world.Look();
        view.Zoom = Launch.Number("--zoom", scene == "sawmill" ? 1.8f : 2.1f);
        view.CameraOn = machine.Pos + Vector2.Down * .9f;
        view.CameraPitch = Launch.Number("--camera-pitch", 40);
        panel.Select(machine);
    }

    private Thing WarmPress() {
        var press = FittedPress(Clearing);
        var state = press.SteamPress!;
        world.S.Backpack.Add("steel_bar", 9);
        world.S.Backpack.Add(SteamEngineSlot.Coal, 5);
        world.QueueBatch(press, "steel_pipe", 9);
        world.Transfer(world.Backpack, state.Supplies, SteamEngineSlot.Coal, 5);
        world.Transfer(world.Backpack, state.Supplies, GiveWater(), 1);
        world.Transfer(world.Backpack, state.Supplies, GiveWater(), 1);
        var worker = WorkerAt("Marta", SteamPresses.Stand(press));
        world.SetDuty(worker, press, JobKind.Produce, true);
        StageRepair(press);
        WarmTo(press, 72);
        return press;
    }

    private Thing WarmSawmill() {
        var mill = world.Add(ThingKind.Sawmill, Clearing);
        world.Player = Clearing + Vector2.Down * 3;
        world.S.Backpack.Add(SteamEngines.Item, 1);
        world.Sawmill.FitEngine(mill, true);
        mill.Inventory.Add(Sawmill.Coal, 3);
        mill.Inventory.Add(Water.Liquid, 6);
        var worker = WorkerAt("Marta", mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        StageRepair(mill);
        for (int round = 1; round <= 2; round++) {
            LoadLog(mill);
            for (int i = 0; i < 800 && mill.Rounds < round; i++) world.Tick(.02f, sleeping: true);
            if (mill.Rounds != round) throw new InvalidOperationException("The Sawmill should finish each Log before loading another.");
        }
        LoadLog(mill);
        WarmTo(mill, 86);
        return mill;
    }

    private Thing Rain(bool covered) {
        var press = FittedPress(Clearing);
        var sheltered = FittedPress(Clearing + Vector2.Left * 4, Mathf.Pi / 2);
        world.Player = sheltered.Pos + Vector2.Down * 3;
        foreach (var (item, count) in world.Data.Buildings[ThingKind.Tent].Cost) world.S.Backpack.Add(item, count);
        if (world.Construction.Build(ThingKind.Tent, sheltered.Pos) == null)
            throw new InvalidOperationException("The Tent should fit above the Steam press.");
        world.S.WeatherSeed = 1940;
        world.S.Time = world.Weather.RainWindow(1).Start + .1f;
        for (int i = 0; i < 180; i++) world.Tick(.25f, sleeping: true);
        if (press.Wetness < .6 || sheltered.Wetness != 0)
            throw new InvalidOperationException("The exposed drive should get wet while the covered drive stays dry.");
        return covered ? sheltered : press;
    }

    private Thing FittedPress(Vector2 at, float rotation = 0) {
        var press = world.Add(ThingKind.SteamPress, at, rotation: rotation);
        world.Player = at + Vector2.Down * 2.6f;
        world.S.Backpack.Add(SteamEngines.Item, 1);
        world.SteamPresses.SetEngine(press, install: true);
        return press;
    }

    private void WarmTo(Thing machine, float temperature) {
        for (int i = 0; i < 800 && machine.Temperature < temperature; i++) world.Tick(.02f, sleeping: true);
        if (machine.Temperature < temperature || MachineryCondition.Broken(machine))
            throw new InvalidOperationException("A working machine should reach the warning temperature.");
    }

    private string GiveWater() {
        var bottle = Vessels.Holding(Water.Empty, world.S.NextId++, Water.Capacity, Water.Liquid, Water.Capacity);
        world.S.Backpack.Add(bottle);
        return bottle.Key;
    }

    private void LoadLog(Thing mill) {
        var log = world.Add(ThingKind.Log, mill.ToWorld(SawmillSite.Intake), 21);
        world.Sawmill.Receive(mill, log);
    }

    private void StageRepair(Thing machine) {
        var at = machine.Pos + new Vector2(-1.5f, -2.7f);
        var tools = world.Add(ThingKind.Toolstation, at);
        tools.Inventory.Add("steel_hammer", 1);
        var post = world.Add(ThingKind.Signpost, at - Vector2.One * 2);
        WorkerAt("Rowan", post.Pos + Vector2.One);
    }

    private Worker WorkerAt(string name, Vector2 at, WorkerTier tier = WorkerTier.Base) {
        var worker = new Worker { Id = world.S.NextId++, Name = name, Pos = at, Tier = tier };
        world.S.Workers.Add(worker);
        return worker;
    }
}
