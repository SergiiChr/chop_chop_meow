using Godot;

namespace ChopChopMeow;

/// <summary>A real oven batch with staged supplies and a known first loading outcome for review.</summary>
internal static class CokeOvenReview {
    internal static void Stage(World world, WorldView view, SidePanel panel, Control ui, string mode) {
        if (mode == "metalworking") {
            StageMetalworking(world, view);
            return;
        }
        Vector2 at = Terrain.Spawn + new Vector2(1, -3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 36 || t.Kind == ThingKind.Tree && t.Pos.DistanceSquaredTo(at) < 100);
        world.S.Time = world.Data.DaySeconds * .22f;
        world.Player = at + new Vector2(2.9f, 2.5f);
        if (mode == "map") {
            GiveMetalworkingBook(world);
            world.S.Backpack.Add("stone_brick", 1);
            world.Got("stone_brick");
            world.Look();
            view.CameraOn = at;
            panel.Open(Page.Backpack);
            return;
        }
        bool fall = mode is "fall" or "skilled";
        // Set up a real attempt whose draw would cause a fall for an ordinary worker.
        while (BeehiveCokeOven.Falls(world.S.NextId, 0) != fall) world.S.NextId++;
        if (mode == "placement") {
            GiveMetalworkingBook(world);
            world.Schematics.Read(Schematics.MetalworkingBook);
            foreach (var (item, amount) in world.Data.Buildings[ThingKind.BeehiveCokeOven].Cost) world.S.Backpack.Add(item, amount);
            world.Look();
            view.CameraOn = at;
            view.Zoom = Launch.Number("--zoom", 1.8f);
            panel.Open(Page.Build);
            return;
        }
        var oven = world.Add(ThingKind.BeehiveCokeOven, at);
        world.Player = mode is "player" or "resume" ? BeehiveCokeOven.Stand(oven) : world.Player;
        if (mode is "collect" or "pickup") {
            oven.Inventory.Add(BeehiveCokeOven.Coke, BeehiveCokeOven.CokePerBatch);
            if (mode == "collect") {
                world.Player = BeehiveCokeOven.Stand(oven);
                panel.Select(oven);
                if (!Launch.Has("--panel")) view.GetTree().CreateTimer(.75).Timeout += () => panel.Player.RakeCoke(oven, BeehiveCokeOven.CokePerBatch);
            } else {
                world.Player = at - Vector2.One * 3;
                var chest = world.Add(ThingKind.Chest, at + new Vector2(0, 4.4f));
                world.SetFilter(chest, Inventory.Everything, false, true);
                var hauler = new Worker { Id = world.S.NextId++, Name = "Marta", Pos = BeehiveCokeOven.Stand(oven) };
                world.S.Workers.Add(hauler);
                world.S.Milestones.Add("assigned");
                view.GetTree().CreateTimer(.75).Timeout += () => world.SetDuty(hauler, oven, JobKind.Haul, true);
            }
        } else if (mode == "player") world.S.Backpack.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        else if (mode == "haul") StageHauling(world, view, oven);
        else if (mode == "resume") StageResume(world, view, panel, oven);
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
        view.Zoom = Launch.Number("--zoom", 2.05f);
        if (mode is "player" or "resume" || Launch.Has("--panel")) panel.Select(oven);
        if (Launch.Has("--hide-ui")) ui.Hide();
    }

    private static void GiveMetalworkingBook(World world) {
        world.Schematics.ReachTimberLimit();
        world.Got(Schematics.MetalworkingBook);
        world.S.Backpack.Add(Schematics.MetalworkingBook, 1);
    }

    /// <summary>Starts with Coal in storage so the same worker hauls, loads and takes the Coke out.</summary>
    private static void StageHauling(World world, WorldView view, Thing oven) {
        var chest = world.Add(ThingKind.Chest, oven.Pos + new Vector2(0, 4.4f));
        world.SetFilter(chest, Inventory.Everything, false, true);
        chest.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        var worker = new Worker { Id = world.S.NextId++, Name = "Marta", Pos = chest.Pos - Vector2.One * .8f };
        world.S.Workers.Add(worker);
        world.S.Milestones.Add("assigned");
        if (Launch.Has("--panel")) return;
        view.GetTree().CreateTimer(1).Timeout += () => {
            world.SetDuty(worker, oven, JobKind.LoadCokeOven, true);
            world.SetDuty(worker, oven, JobKind.Haul, true);
        };
    }

    /// <summary>Saves one manual load on the steps and returns the same player on a new peer before the pour.</summary>
    private static void StageResume(World world, WorldView view, SidePanel panel, Thing oven) {
        const string owner = "oven-review";
        world.Vacate();
        world.Claim(owner);
        world.Arrive(owner, 21);
        oven.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        view.GetTree().CreateTimer(.8).Timeout += () => world.CokeOven.Load(oven);
        view.GetTree().CreateTimer(1.9).Timeout += () => {
            world.Deserialize(world.Serialize());
            world.Vacate();
            world.Claim(owner);
            world.Arrive(owner, 42);
            if (world.Find(oven.Id) is not { CokeOvenLoading: { OperatorId: 42 } } resumed)
                throw new System.InvalidOperationException("The saved player should resume the load on the new peer.");
            panel.Select(resumed);
            world.Say("Saved load resumed after rejoining.");
        };
    }

    /// <summary>Starts at the newly revealed goal with spending money and a post served by Town.</summary>
    private static void StageMetalworking(World world, WorldView view) {
        Vector2 at = Terrain.Point(Terrain.Waterline(0) - 10, 0);
        world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 25 && t.Kind != ThingKind.Water);
        world.S.Time = world.Data.DaySeconds * .22f;
        world.Add(ThingKind.Signpost, at);
        world.Player = at - Terrain.Seaward * 1.3f;
        world.S.Backpack.Add(Inventory.Coins, 100);
        world.Schematics.ReachTimberLimit();
        world.Look();
        view.CameraOn = at;
        view.Zoom = Launch.Number("--zoom", 1.8f);
    }
}
