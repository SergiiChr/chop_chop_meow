using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A lakeside hand pump, a bare and an insulated run, and a worker to repair the bursts.</summary>
internal sealed class WinterPipeReview(World world, WorldView view, SidePanel panel) {
    public void Show(string mode) {
        if (mode is not ("winter" or "spring" or "valve")) throw new ArgumentException("Use winter, spring or valve for --winter-pipes-review.");
        var shore = Terrain.TileAt(Terrain.WaterPoint(Terrain.Lake + Vector2.Up));
        while (!Terrain.InLake(shore)) shore += Vector2I.Down;
        var inlet = shore + Vector2I.Up;
        var fork = inlet + Vector2I.Up;
        var west = fork + Vector2I.Left * 2;
        var east = fork + Vector2I.Right * 2;
        var dry = fork + Vector2I.Up * 2;
        const int FarmRun = 5;
        var farmTile = fork + Vector2I.Up * FarmRun;
        bool valve = mode == "valve";
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Pos.DistanceTo(fork) < (valve ? 12 : 8));
        world.Player = fork + Vector2I.Up * 3;

        world.S.Backpack.Add("steel_pipe", valve ? 45 : 30);
        world.S.Backpack.Add("pipe_insulation", 5);
        var materials = world.Data.Buildings[ThingKind.Pump].Cost;
        foreach (var (item, count) in materials) world.S.Backpack.Add(item, count);
        var pump = world.Construction.Build(ThingKind.Pump, shore)
            ?? throw new InvalidOperationException($"Water pump: {world.Construction.PlacementBlock(ThingKind.Pump, shore)}");
        var westTank = world.Add(ThingKind.Barrel, west);
        var eastTank = world.Add(ThingKind.Barrel, east);
        FitPlumbing(westTank);
        FitPlumbing(eastTank);
        if (valve) {
            world.Player = farmTile + Vector2I.Down * 2;
            foreach (var (item, count) in world.Data.Buildings[ThingKind.Farm].Cost) world.S.Backpack.Add(item, count);
            var farm = world.Construction.Build(ThingKind.Farm, farmTile)
                ?? throw new InvalidOperationException($"Farm plot: {world.Construction.PlacementBlock(ThingKind.Farm, farmTile)}");
            FitPlumbing(farm);
            world.Farms.SetValve(farm, closed: true);
            if (!farm.FarmValveClosed) throw new InvalidOperationException("The farm valve should start closed.");
        }

        world.Player = fork + Vector2I.Up;
        Lay(shore, Mathf.Pi / 2, true);
        Lay(inlet, Mathf.Pi / 2, true);
        Lay(fork, 0, true, valve ? PipeShape.Cross : PipeShape.Tee);
        Lay(west + Vector2I.Right, 0, false);
        Lay(west, 0, false);
        Lay(east + Vector2I.Left, 0, true);
        Lay(east, 0, true);
        if (valve) {
            for (int segment = 1; segment <= FarmRun; segment++) Lay(fork + Vector2I.Up * segment, Mathf.Pi / 2, false);
        } else Lay(dry, 0, false);

        if (!valve) {
            var rack = world.Add(ThingKind.Toolstation, fork + new Vector2I(-3, -2));
            rack.Inventory.Add("steel_hammer", 1);
            world.S.Backpack.Add(Inventory.Coins, 100);
        }
        world.Player = pump.ToWorld(World.BellowsStand);
        world.S.Time = 90 * world.Data.DaySeconds - 15;
        for (int i = 0; i < 10; i++) world.Pump(pump);
        world.Tick(12, sleeping: true);
        if (world.PipeReading(west).Liters != 1 || eastTank.Inventory[Water.Liquid] == 0)
            throw new InvalidOperationException("The hand pump should fill both pipe runs and deliver water to the barrel before winter.");
        world.Tick(3, sleeping: true);
        if (!world.SteelPipes.Broken(west) || world.SteelPipes.Broken(east) || valve && !world.SteelPipes.Broken(farmTile))
            throw new InvalidOperationException("The winter dawn should burst the bare run and leave the insulated run working.");
        world.S.Time = (mode == "spring" ? 120.16f : 90.16f) * world.Data.DaySeconds;
        if (valve) world.Player = farmTile + Vector2I.Down;
        else world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Milo", Pos = fork + Vector2I.Up });
        world.Tick(0);

        view.Zoom = Launch.Number("--zoom", valve ? 1.45f : 2.3f);
        view.CameraOn = valve ? fork + Vector2I.Up * 2 : inlet;
        panel.Close();

        void FitPlumbing(Thing receiver) {
            world.Player = receiver.Pos + Vector2.Up;
            if (world.Transfer(world.Backpack, receiver.PlumbingSlot!, "steel_pipe", Plumbing.InstallCost) != Plumbing.InstallCost)
                throw new InvalidOperationException("The receiver should have its plumbing fitted.");
        }

        void Lay(Vector2I at, float rotation, bool insulated, PipeShape shape = PipeShape.Straight) {
            world.Construction.Build(insulated ? ThingKind.InsulatedPipe : ThingKind.SteelPiping, at, rotation, shape);
            if (!world.SteelPipes.Laid(at)) throw new InvalidOperationException($"Could not lay the pipe at {at}.");
            if (world.SteelPipes.Insulated(at) != insulated) throw new InvalidOperationException($"Unexpected insulation at {at}.");
        }
    }
}
