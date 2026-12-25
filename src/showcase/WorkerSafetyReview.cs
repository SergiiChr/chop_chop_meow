using Godot;

namespace ChopChopMeow;

/// <summary>Shows the warning and a staged incident with F8, then brings dusk forward with F7.</summary>
internal sealed partial class WorkerSafetyReview : Node {
    private static readonly StandardMaterial3D Debris = ModelKit.Flat(new Color("deb48d"));
    private static readonly StandardMaterial3D Sparks = ModelKit.Flat(new Color("ffd27a"));
    private World world = null!;
    private WorldView view = null!;
    private Thing anvil = null!;
    private Worker worker = null!;
    private Worker bystander = null!;
    private bool happened;

    internal void Stage(World fixture, WorldView scene, SidePanel panel) {
        world = fixture; view = scene;
        var at = Terrain.Spawn;
        world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 25);
        world.S.Time = world.Data.DaySeconds * .2f;
        world.Player = at + new Vector2(2.6f, 1.8f);
        anvil = world.Add(ThingKind.Anvil, at);
        anvil.Tools!.Add("steel_hammer", 1);
        world.SetRecipe(anvil, "steel_parts");
        anvil.Inventory.Add("steel_bar", 12);
        worker = new Worker { Id = world.S.NextId++, Name = "Marta", Pos = at + new Vector2(.8f, .6f) };
        bystander = new Worker { Id = world.S.NextId++, Name = "Ivo", Pos = at + new Vector2(-.95f, -.4f) };
        world.S.Workers.AddRange([worker, bystander]);
        world.SetDuty(worker, anvil, JobKind.Produce, true);
        world.WorkerSafety.RegisterWarning(anvil.Kind, new(
            "An unsecured piece can fly off the anvil and hit a worker.",
            "A Skilled operator secures the piece before striking."));
        view.CameraOn = at;
        view.Zoom = Launch.Number("--zoom", 3.3f);
        if (view.Sounds != null) view.Sounds.MusicVolume = 0;
        view.WorkerSafetyIncidentShown += ShowImpact;
        view.AddChild(this);
        world.Look();
        panel.Select(anvil);
    }

    public override void _UnhandledKeyInput(InputEvent ev) {
        if (ev is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode == Key.F7 && happened && !world.Dusk) {
            // Leave a fraction of a second for the real dusk tick to send Marta on medical leave.
            world.S.Time = (world.Day - 1 + world.Data.DuskStarts) * world.Data.DaySeconds - .25f;
            GetViewport().SetInputAsHandled();
        }
        if (key.PhysicalKeycode != Key.F8 || happened) return;
        happened = true;
        world.WorkerSafety.Report(anvil, anvil.Pos, worker, "An unsecured piece flew off the anvil.", "loose_piece", "rock_blast",
            [new(worker, 30, WorkerSafetyReaction.Blood), new(bystander, 100, WorkerSafetyReaction.Blood)]);
        GetViewport().SetInputAsHandled();
    }

    private void ShowImpact(WorkerSafetyIncident incident) {
        if (incident.StationId != anvil.Id || incident.Cue != "loose_piece") return;
        float floor = world.WalkingHeight(incident.At);
        var at = WorldView.To3(incident.At, floor + .82f);
        view.Burst(at, Debris, 10, 3.5f, 1.2f, 7, .1f, floor: floor);
        view.Burst(at, Sparks, 30, 3.8f, .55f, 6, .048f, floor: floor);
    }

    public override void _ExitTree() => view.WorkerSafetyIncidentShown -= ShowImpact;
}
