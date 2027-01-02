using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The Workshop showcase follows a Steam engine order or demonstrates assembly with a mine cart.</summary>
internal sealed partial class WorkshopReview(World world, WorldView view, Thing workshop, string scene) : Node {
    private const float StepSeconds = 6;
    internal static readonly WorkshopProject Cart = new("Mine cart", MineCartShape.Icon, [
        new("Assemble the chassis", StepSeconds, new() { ["steel_parts"] = 4 }, "steel_parts", new(-.055f, .297f, 0)),
        new("Fit the hopper", StepSeconds, new() { ["steel_sheet"] = 2 }, "steel_sheet", new(-.055f, .297f, 0))
    ], new(0, .635f, -.48f)) { WorkStand = new(-.71f, 0) };
    private const string ProjectId = "workshop_review_mine_cart";
    private MineCartShape cart = null!;
    private Worker? builder;
    private bool prepared;

    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        var at = new Vector2(111, 146);
        float rotation = Math.Clamp(Launch.Number("--workshop-turn", 0), 0, 3) * Mathf.Pi / 2;
        world.S.Things.RemoveAll(t => t.TakesGround && t.Pos.DistanceSquaredTo(at) < 13 * 13);
        world.Player = at + new Vector2(0, 5.25f).Rotated(rotation);
        world.S.Time = world.Data.DaySeconds * .35f;
        foreach (var (item, count) in world.Data.Buildings[ThingKind.Workshop].Cost) world.S.Backpack.Add(item, count);
        world.S.Backpack.Add("steel_sheet", 2);
        world.S.Backpack.Add("steel_parts", 4);
        view.Zoom = Launch.Number("--zoom", 1.45f);
        view.CameraPitch = Launch.Number("--workshop-pitch", 35);
        if (scene == "engine-outside") {
            world.Add(ThingKind.SteamEngine, at, 1, rotation);
            world.Player = at + Vector2.Left * 4;
            view.CameraOn = at;
            view.ReviewCameraLift = .62f;
            view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
            panel.Close();
            if (Launch.Has("--hide-ui")) ui.Hide();
            world.Tick(0);
            return;
        }
        if (scene == "site") { panel.Open(Page.Build); return; }
        var built = world.Construction.Build(ThingKind.Workshop, at, rotation)
            ?? throw new InvalidOperationException("The Workshop review clearing should fit the rotated building.");
        world.Player = built.ToWorld(scene == "open" ? WorkshopSite.WorkStand : Cart.WorkStand);
        var stock = built.Inventory;
        if (scene == "haul") {
            var chest = world.Add(ThingKind.Chest, built.ToWorld(new Vector2(-5, 5)));
            var hauler = new Worker { Id = world.S.NextId++, Name = "Morgan", Pos = chest.Pos + Vector2.Left };
            world.S.Workers.Add(hauler);
            world.SetDuty(hauler, built, JobKind.Haul, true);
            stock = chest.Inventory;
        }
        world.Transfer(world.Backpack, stock, "steel_sheet", 2);
        world.Transfer(world.Backpack, stock, "steel_parts", scene == "steam-engine" ? 2 : 4);
        if (scene == "steam-engine") {
            world.S.Milestones.Add(Schematics.SteamTechnologyRead);
            stock.Add(SteamEngines.Cylinder, 1);
            stock.Add(SteamEngines.Flywheel, 1);
            world.Player = world.SteamEngines.Stand(built);
            world.SteamEngines.Toggle(built);
            view.CameraTurn = Launch.Number("--camera-turn", -79 - Mathf.RadToDeg(rotation));
            view.CameraPitch = Launch.Number("--workshop-pitch", 47);
            view.AddChild(new WorkshopReview(world, view, built, scene));
        } else if (scene == "worker") {
            var builder = new Worker { Id = world.S.NextId++, Name = "Morgan", Pos = world.Player, Tier = WorkerTier.Skilled };
            world.S.Workers.Add(builder);
            world.Player = built.ToWorld(new Vector2(2.5f, 1.9f));
            view.CameraOn = built.ToWorld(new Vector2(0, 1.4f));
            view.AddChild(new WorkshopReview(world, view, built, scene) { builder = builder });
        } else if (scene != "open") view.AddChild(new WorkshopReview(world, view, built, scene));
        if (Launch.Has("--panel")) panel.Select(built); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        world.Tick(0);
    }

    public override void _Process(double delta) {
        if (scene == "steam-engine") {
            var offset = workshop.WorkshopWork is { } work ? Workshops.AssemblyOffset(work, SteamEngines.Project) : WorkshopSite.Checkout;
            view.CameraOn = workshop.ToWorld(offset);
            if (workshop.WorkshopWork == null) SetProcess(false);
            return;
        }
        if (!prepared) {
            if (view.PropOf(workshop.Id) is not WorkshopProp prop) return;
            Prepare(prop);
            if (scene is not ("run" or "haul" or "worker")) { SetProcess(false); return; }
        }
        if (builder != null) {
            builder.Assignment = workshop.Id;
            world.Workshops.Work(workshop, builder, (float)delta);
        } else world.Workshops.Work(workshop, world.Me, (float)delta);
        ShowCart();
        if (workshop.WorkshopWork is { Progress: 1 } && ReleaseCart()) SetProcess(false);
    }

    private void Prepare(WorkshopProp prop) {
        prepared = true;
        world.Data.WorkshopProjects.Add(ProjectId, Cart with { Use = ToggleWork });
        if (!world.Workshops.Start(workshop, ProjectId)) throw new InvalidOperationException("The mine cart needs an empty bay.");
        cart = new MineCartShape(prop.AssemblyMount);
        if (scene is not ("haul" or "run" or "worker")) world.Workshops.Work(workshop, world.Me, scene == "frame" ? StepSeconds * .82f : StepSeconds);
        if (scene == "fitting") world.Workshops.Work(workshop, world.Me, StepSeconds * .5f);
        if (scene is "checkout" or "outside" or "blocked") {
            world.Workshops.Work(workshop, world.Me, StepSeconds);
            if (scene == "blocked") world.Add(ThingKind.Crate, workshop.ToWorld(WorkshopSite.Checkout));
            else world.Workshops.Work(workshop, world.Me, scene == "checkout" ? Workshops.CheckoutSeconds * .75f : Workshops.CheckoutSeconds);
        }
        ShowCart();
        if (scene == "outside" && !ReleaseCart()) throw new InvalidOperationException("The mine cart should check out at the end of the apron.");
    }

    private void ToggleWork(World game, Thing site) {
        if (game != world || site != workshop || builder != null) return;
        SetProcess(site.WorkshopWork?.Builder != game.Me.Id);
    }

    public override void _ExitTree() {
        if (prepared) world.Data.WorkshopProjects.Remove(ProjectId);
    }

    private bool ReleaseCart() {
        return world.Workshops.Release(workshop, at => {
            cart.Root.Reparent(view);
            cart.Root.GlobalPosition = WorldView.To3(at, world.WalkingHeight(at));
            return true;
        });
    }

    private void ShowCart() {
        if (workshop.WorkshopWork is not { } work) return;
        cart.Chassis.Visible = work.Step >= 1 || work.Progress >= WorkshopRoute.Fitted;
        cart.Hopper.Visible = work.Step >= 2;
        cart.Roll(Workshops.AssemblyOffset(work, Cart).Y);
    }
}
