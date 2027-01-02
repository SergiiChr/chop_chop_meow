using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Fells a tall tree on whoever a scene puts in its way, a second and a half after the scene opens.</summary>
internal sealed partial class FallingTreeReview : Node {
    private const float FellsAfter = 1.5f, CutAfter = 5.5f;
    private World world = null!;
    private Thing tree = null!, trunk = null!;
    private string scene = "";
    private float clock;
    private readonly List<(Worker Worker, Vector2 At)> standing = new();
    private Wolf? wolf;
    private ValleyDeer? deer;
    private RatBurrow? burrow;
    private Owl? owl;
    private TradeOrder? order;
    private Worker? geologist;
    private Vector2 wolfAt, deerAt, orderAt, geologistAt, ratAt, owlAt;

    /// <param name="scene">
    /// <c>people</c> puts a worker and a courier under the trunk and a worker under the crown, <c>branches</c> the geologist, a wolf, a deer and a courier under the crown only, <c>small</c> a rat, an owl and a firebug there,
    /// <c>badlands</c> a Badlands animal there, <c>player</c> the player,
    /// <c>animals</c> a wolf, a deer, a rat and an owl, <c>cabin</c> a cabin with a worker beside it, and <c>timber</c> has a woodcutter yell to three others.
    /// </param>
    internal void Stage(World fixture, WorldView view, string scene) {
        (world, this.scene) = (fixture, scene);
        var at = Terrain.Spawn;
        world.WolfPatrols.KeepDensShut();
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Kind != ThingKind.Water && t.Pos.DistanceSquaredTo(at) < 40 * 40);
        world.S.Workers.Clear(); world.S.Wolves.Clear(); world.S.ValleyDeer.Clear(); world.S.Orders.Clear();
        world.S.NextDeerVisit = world.Time + world.Data.DaySeconds;
        // The second day has a geologist about.
        world.S.Time = world.Data.DaySeconds * (1 + (scene switch { "animals" or "branches" => world.Data.DuskStarts + .005f, "small" => world.Data.NightStarts + .005f, _ => .22f }));
        if (scene == "badlands") {
            int animal = (int)Launch.Number("--badlands-animal", 0);
            at = BadlandsWildlife.At(animal, world.Time + FellsAfter + 2.2f).Position;
            world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 20 * 20);
        }
        do {
            world.S.Things.RemoveAll(t => t == tree);
            tree = world.Add(ThingKind.Tree, at, 42);
        } while (TreePlanting.Tallness(tree.Id) < .8f || WorldModels.TreeLook(tree.Id).Species != (int)Launch.Number("--tree-species", 0));
        tree.TreeStage = (int)Launch.Number("--tree-stage", 0);
        tree.Remaining = Math.Max(1, (int)(World.TreeWood * Math.Min(1, TreePlanting.GrowthScale(tree.TreeStage))));
        var body = new FallingBody(tree, 0, 0);
        var crown = at + new Vector2(body.Length * .62f, body.CrownRadius * .62f);
        world.Player = at + new Vector2(-1.5f, 3.4f);
        switch (scene) {
            case "branches":
                // Everyone stands under the crown, clear of the trunk and of the tent.
                var across = Vector2.Down * (2 * (crown.Y - at.Y));
                var day = world.Day;
                world.S.GeologicalSurveyOrders.Clear();
                world.S.GeologicalSurveyOrders.Add(new(SurveyZone.At(at)!.Value.Id, day - 1, 1));
                geologist = new Worker { Id = world.S.NextId++, Name = "Geologist" };
                geologistAt = crown - across + Vector2.Left * .5f;
                var tent = geologistAt + Vector2.Up * GeologistVisit.TentDoor;
                world.S.GeologistVisit = new(0, 0, geologist, 0, new GeologistCamp((int)tent.X, (int)tent.Y, 1));
                wolf = new Wolf { Facing = MathF.PI / 2.3f, Target = world.Me.Id };
                wolfAt = crown + Vector2.Right * 1.1f;
                world.S.Wolves.Add(wolf);
                deer = new ValleyDeer { Id = 1, Route = 0, Antlers = true, Heading = 0 };
                deerAt = crown - across + Vector2.Right * 1.6f;
                world.S.ValleyDeer.Add(deer);
                order = new TradeOrder { Id = 1, Goods = new() { ["wood"] = 5 }, Buying = true, Value = 20 };
                orderAt = crown + Vector2.Left * .6f;
                world.S.Orders.Add(order);
                break;
            case "small":
                world.S.RatBurrows.Clear();
                burrow = new RatBurrow { Id = world.S.NextId++, X = at.X + 9, Y = at.Y, Rat = new Rat() };
                owl = new Owl { Id = world.S.NextId++ };
                world.S.Owls.Add(owl);
                world.Add(ThingKind.Firebug, crown + Vector2.Right * .5f, 1);
                (ratAt, owlAt) = (crown + Vector2.Left * .5f, crown);
                break;
            case "badlands":
                // The crown comes down where the animal will have walked to.
                tree.Pos = at - (crown - at);
                world.Player = at + new Vector2(0, 6);
                at = tree.Pos;
                break;
            case "player":
                world.Player = at + Vector2.Right * Math.Min(2.6f, body.Length * .6f);
                break;
            case "animals":
                wolf = new Wolf { Facing = MathF.PI / 2.3f, Target = world.Me.Id };
                wolfAt = at + Vector2.Right * 3.6f;
                world.S.Wolves.Add(wolf);
                deer = new ValleyDeer { Id = 1, Route = 0, Antlers = true, Heading = MathF.PI / 2 };
                deerAt = at + Vector2.Right * 2;
                world.S.ValleyDeer.Add(deer);
                world.S.RatBurrows.Clear();
                burrow = new RatBurrow { Id = world.S.NextId++, X = at.X + 9, Y = at.Y, Rat = new Rat() };
                owl = new Owl { Id = world.S.NextId++ };
                world.S.Owls.Add(owl);
                (ratAt, owlAt) = (at + Vector2.Right * 4.55f, at + Vector2.Right * 5.2f);
                break;
            case "cabin":
                world.Add(ThingKind.Hut, at + Vector2.Right * 3.6f);
                break;
            case "timber":
                Stand(at + Vector2.Left * 1.1f);
                Stand(at + new Vector2(2, .2f)); Stand(at + new Vector2(3.4f, -.5f)); Stand(at + new Vector2(4.8f, .7f));
                break;
            case "people":
                Stand(at + Vector2.Right * 2);
                Stand(at + new Vector2(body.Length * .68f, body.CrownRadius * .75f));
                order = new TradeOrder { Id = 1, Goods = new() { ["wood"] = 5 }, Buying = true, Value = 20 };
                orderAt = at + Vector2.Right * 3.9f;
                world.S.Orders.Add(order);
                break;
            default: throw new ArgumentException($"--falling-tree must be people, branches, small, badlands, player, animals, cabin or timber: {scene}");
        }
        view.CameraOn = scene == "small" ? crown : at + Vector2.Right * 2.6f;
        view.Zoom = Launch.Number("--zoom", 2.6f);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 42);
        if (view.Sounds != null) view.Sounds.MusicVolume = 0;
        view.AddChild(this);
        world.Look();
        Hold();
    }

    private void Stand(Vector2 at) {
        var worker = new Worker { Id = world.S.NextId++, Name = $"Worker {standing.Count + 1}", Pos = at };
        world.S.Workers.Add(worker);
        standing.Add((worker, at));
    }

    /// <summary>Whether those under the tree hear the yell and run.</summary>
    private bool Yelled => scene == "timber" || Launch.Has("--yell");

    /// <summary>Keeps everyone on their mark until the tree has them, or until the yell where they hear it.</summary>
    private void Hold() {
        if (Yelled && clock >= FellsAfter) return;
        foreach (var (worker, at) in standing) if (worker.Shove == null && worker.Health == Worker.FullHealth) worker.Pos = at;
        if (wolf is { Health: > 0, Toppled: false } && wolf.Health == world.Data.WolfHealth) { wolf.Pos = wolfAt; wolf.Stagger = .2f; }
        if (deer is { Activity: not DeerActivity.Downed, Health: ValleyDeer.FullHealth }) (deer.Pos, deer.Activity, deer.Until) = (deerAt, DeerActivity.Foraging, world.Time + 25);
        if (burrow != null && world.S.CrushedAnimals.Count + world.S.StruckAnimals.Count == 0) {
            // Rats go home before night, so this one is brought out again until the tree has it.
            burrow.Rat = new Rat { Pos = ratAt, Activity = RatActivity.Searching };
            burrow.EmptiedAt = 0;
            if (!world.S.RatBurrows.Contains(burrow)) world.S.RatBurrows.Add(burrow);
        }
        if (owl != null && world.TreeFalls.Find(StruckAnimalKind.Owl, owl.Id) == null) (owl.X, owl.Y, owl.Height) = (owlAt.X, owlAt.Y, world.WalkingHeight(owlAt) + (scene == "small" ? 1.6f : .4f));
        if (geologist is { Health: Worker.FullHealth }) geologist.Pos = geologistAt;
        if (order is { Health: Worker.FullHealth }) order.Pos = orderAt;
    }

    public override void _Process(double delta) {
        float before = clock;
        clock += (float)delta;
        if (before < FellsAfter && clock >= FellsAfter) {
            trunk = world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: true)!;
            if (!Yelled) world.TreeFalls.Falling[0].Warned = false;
        }
        if (world.TreeFalls.Falling.Count > 0 || clock < FellsAfter) Hold();
        // The trunk is cleared away to show what lies under it.
        if (Launch.Has("--clear-trunk") && before < CutAfter && clock >= CutAfter) world.S.Things.Remove(trunk);
    }
}
