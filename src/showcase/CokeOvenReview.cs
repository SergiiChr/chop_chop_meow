using Godot;

namespace ChopChopMeow;

/// <summary>A real oven batch with staged supplies and a known first loading outcome for review.</summary>
internal static class CokeOvenReview {
    internal static void Stage(World world, WorldView view, SidePanel panel, Control ui, string mode) {
        Vector2 at = Terrain.Spawn + new Vector2(1, -3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 36);
        world.S.Time = world.Data.DaySeconds * .22f;
        world.Player = at + new Vector2(2.9f, 2.5f);
        bool fall = mode is "fall" or "skilled";
        // Set up a real attempt whose draw would cause a fall for an ordinary worker.
        while (BeehiveCokeOven.Falls(world.S.NextId, 0) != fall) world.S.NextId++;
        if (mode == "placement") {
            world.Schematics.ReachTimberLimit();
            world.Got(Schematics.MetalworkingBook);
            world.S.Backpack.Add(Schematics.MetalworkingBook, 1);
            world.Schematics.Read(Schematics.MetalworkingBook);
            foreach (var (item, amount) in world.Data.Buildings[ThingKind.BeehiveCokeOven].Cost) world.S.Backpack.Add(item, amount);
            world.Look();
            view.CameraOn = at;
            view.Zoom = Launch.Number("--zoom", 1.8f);
            panel.Open(Page.Build);
            return;
        }
        var oven = world.Add(ThingKind.BeehiveCokeOven, at);
        world.Player = mode == "player" ? BeehiveCokeOven.Stand(oven) : world.Player;
        if (mode == "player") world.S.Backpack.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        else if (mode is "ordinary" or "skilled" or "fall") {
            var worker = new Worker {
                Id = world.S.NextId++,
                Name = mode == "skilled" ? "Ivo" : "Marta",
                Tier = mode == "skilled" ? WorkerTier.Skilled : WorkerTier.Base,
                Pos = BeehiveCokeOven.Stand(oven) + new Vector2(-.8f, .5f),
            };
            world.S.Workers.Add(worker);
            world.S.Milestones.Add("assigned");
            oven.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
            if (Launch.Has("--panel")) panel.Select(oven);
            else view.GetTree().CreateTimer(.85).Timeout += () => world.SetDuty(worker, oven, JobKind.LoadCokeOven, true);
        }
        world.Look();
        view.CameraOn = at + new Vector2(0, .16f);
        view.Zoom = Launch.Number("--zoom", 3.2f);
        if (mode == "player" || Launch.Has("--panel")) panel.Select(oven);
        if (Launch.Has("--hide-ui")) ui.Hide();
    }
}
