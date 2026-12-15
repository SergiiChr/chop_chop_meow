using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Sets a Workshop beside a level road for inspecting assembly, cargo and driving in the export.</summary>
internal sealed partial class SteamCarReview(World world, Thing car) : Node {
    private float seconds;

    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        var at = new Vector2(26, 26);
        world.S.Things.RemoveAll(t => t.TakesGround && t.Pos.DistanceSquaredTo(at) < 22 * 22);
        world.S.Workers.Clear();
        world.S.Time = world.Data.DaySeconds * .21f;
        world.Player = at + new Vector2(0, 5.25f);
        foreach (var (item, count) in world.Data.Buildings[ThingKind.Workshop].Cost) world.S.Backpack.Add(item, count);
        var workshop = world.Construction.Build(ThingKind.Workshop, at) ?? throw new InvalidOperationException("The Steam car Workshop needs a clear bay.");
        world.Player = Workshops.Stand(workshop, SteamCarAssembly.Project);
        world.Schematics.RevealSteamTechnology();
        world.S.Backpack.Add(Schematics.SteamTechnologyBook, 1);
        world.Got(Schematics.SteamTechnologyBook);
        world.Schematics.Read(Schematics.SteamTechnologyBook);

        foreach (var (item, quantity) in (ReadOnlySpan<(string, int)>)[("steel_parts", 10), ("steel_sheet", 4), ("planks", 8), (SteamEngines.Item, 2), ("stone", 12), ("coal", 5)])
            world.S.Backpack.Add(item, quantity);
        var bottle = Vessels.Holding(Water.Empty, world.S.NextId++, Water.Capacity, Water.Liquid, Water.Capacity);
        world.S.Backpack.Add(bottle);

        view.Zoom = Launch.Number("--zoom", 1.5f);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", 40);
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        if (scene == "work") { panel.Select(workshop); return; }

        world.Workshops.StartOrder(workshop, SteamCarAssembly.Project);
        world.Transfer(world.Backpack, workshop.Inventory, "steel_parts", 10);
        world.Transfer(world.Backpack, workshop.Inventory, "steel_sheet", 4);
        world.Transfer(world.Backpack, workshop.Inventory, "planks", 8);
        world.Transfer(world.Backpack, workshop.Inventory, SteamEngines.Item, 1);
        for (int step = 0; step <= SteamCarAssembly.EngineFitted; step++) {
            world.Workshops.Operate(workshop, SteamCarAssembly.Project, step);
            world.Workshops.BeginTick(9);
        }
        var car = world.ThingsOf(ThingKind.SteamCar)[0];
        world.Player = car.Pos + Vector2.Left * 1.4f;
        world.Transfer(world.Backpack, car.Inventory, "stone", 12);
        world.Transfer(world.Backpack, car.SteamCar!.CoalBunker, "coal", 5);
        world.Transfer(world.Backpack, car.SteamCar.WaterTank, bottle.Key, 1);
        if (scene == "engine-out") world.SteamCars.SetEngine(car, install: false);
        if (scene == "run") {
            world.SteamCars.Board(car);
            view.AddChild(new SteamCarReview(world, car));
        }
        if (Launch.Has("--panel")) panel.Select(car); else panel.Close();
    }

    public override void _Process(double delta) {
        seconds += (float)delta;
        if (seconds < .30f) return;
        if (seconds >= 2.6f) {
            world.SteamCars.Drive(car.Id, 0, 0);
            SetProcess(false);
            return;
        }
        world.SteamCars.Drive(car.Id, 1, seconds is >= .9f and < 1.6f ? 1 : 0);
    }
}
