using Godot;

namespace ChopChopMeow;

/// <summary>Sets out a worn Automaton, a worker and stored supplies for a driven refueling and Workshop service playtest.</summary>
internal sealed partial class AutomatonServiceReview(World world, WorldView view, SidePanel panel) : Node {
    public override void _Ready() {
        var site = new Vector2(26, 26);
        world.S.Things.RemoveAll(t => t.TakesGround && t.Pos.DistanceSquaredTo(site) < 16 * 16);
        world.S.Workers.Clear();
        world.S.Wolves.Clear();
        world.S.DensDestroyed = (1 << WolfPatrols.Dens.Length) - 1;
        world.S.Time = world.Data.DaySeconds * .13f;
        var workshop = world.Add(ThingKind.Workshop, site);
        var actor = world.Add(ThingKind.Automaton, new Vector2(26, 34.6f));
        actor.Automaton!.ActiveSeconds = world.Data.WorkdaySeconds * 3;
        var chest = world.Add(ThingKind.Chest, new Vector2(30, 34));
        chest.Inventory.Add(SteamEngineSlot.Coal, 4);
        var vessel = world.Data.VesselFor(Water.Liquid)!;
        chest.Inventory.Add(world.FullVessel(vessel));
        chest.Inventory.Add(world.FullVessel(vessel));
        var post = world.Add(ThingKind.Signpost, new Vector2(31, 35));
        var worker = new Worker {
            Id = world.S.NextId++,
            Name = "Rowan",
            Pos = post.Pos + Vector2.One,
            Tier = WorkerTier.Skilled
        };
        world.S.Workers.Add(worker);
        world.Player = new Vector2(24, 32);
        view.Zoom = Launch.Number("--zoom", .85f);
        view.CameraPitch = Launch.Number("--camera-pitch", 45);
        view.CameraOn = workshop.Pos + Vector2.Down * 3.8f;
        panel.Select(actor);
        GD.Print("Automaton service review supplies: a Workshop, a service-due Automaton, a Skilled worker, and Coal and filled water bottles in a chest.");
    }
}
