using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The export review of placement and the checkout route with a gauge the size of the assembly envelope.</summary>
internal sealed partial class WorkshopReview(World world, WorldView view, Thing workshop, string scene) : Node {
    private const float StepSeconds = 6;
    private const string Gauge = "workshop_review_gauge";
    private static readonly Material frame = Metal("4a7276", .51f, .35f);
    private static readonly Material measure = Mat("e2bc70", .66f);
    private Node3D? gauge, lower, upper;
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
        if (scene == "site") { panel.Open(Page.Build); return; }
        var built = world.Construction.Build(ThingKind.Workshop, at, rotation)
            ?? throw new InvalidOperationException("The Workshop review clearing should fit the rotated building.");
        world.Player = built.ToWorld(WorkshopSite.WorkStand);
        var stock = built.Inventory;
        if (scene == "haul") {
            var chest = world.Add(ThingKind.Chest, built.ToWorld(new Vector2(-5, 5)));
            var hauler = new Worker { Id = world.S.NextId++, Name = "Morgan", Pos = chest.Pos + Vector2.Left };
            world.S.Workers.Add(hauler);
            world.SetDuty(hauler, built, JobKind.Haul, true);
            stock = chest.Inventory;
        }
        world.Transfer(world.Backpack, stock, "steel_sheet", 2);
        world.Transfer(world.Backpack, stock, "steel_parts", 4);
        if (scene == "worker") {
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
        if (!prepared) {
            if (view.PropOf(workshop.Id) is not WorkshopProp prop) return;
            Prepare(prop);
            if (scene is not ("run" or "haul" or "worker")) { SetProcess(false); return; }
        }
        if (builder != null) {
            builder.Assignment = workshop.Id;
            world.Workshops.Work(workshop, builder, (float)delta);
        } else world.Workshops.Work(workshop, world.Me, (float)delta);
        ShowFrame();
        if (workshop.WorkshopWork is { Progress: 1 } && ReleaseGauge()) SetProcess(false);
    }

    private void Prepare(WorkshopProp prop) {
        prepared = true;
        world.Data.WorkshopProjects.Add(Gauge, new WorkshopProject("Clearance gauge", [
            new("Assemble the frame", StepSeconds, new() { ["steel_parts"] = 4 }, "steel_parts", new Vector3(-1.53f, .34f, .2f)),
            new("Fit the height bars", StepSeconds, new() { ["steel_sheet"] = 2 }, "steel_sheet", new Vector3(-1.53f, .34f, .2f))
        ], new Vector3(0, 1, -2.4f)));
        if (!world.Workshops.Start(workshop, Gauge)) throw new InvalidOperationException("The clearance gauge needs an empty bay.");
        float width = WorkshopSite.MaxAssemblyWidth, length = WorkshopSite.MaxAssemblyLength, height = WorkshopSite.MaxAssemblyHeight;
        gauge = Pivot(prop.AssemblyMount, Vector3.Zero);
        lower = Pivot(gauge, Vector3.Zero);
        foreach (float x in new[] { -width / 2 + .07f, width / 2 - .07f }) {
            Box(lower, new Vector3(.14f, .22f, length), new Vector3(x, .26f, 0), frame);
            foreach (float z in new[] { -1.42f, 1.42f })
                Cylinder(lower, .22f, .22f, .15f, new Vector3(x, .22f, z), frame, new Vector3(0, 0, 90));
        }
        foreach (float z in new[] { -length / 2 + .08f, 0, length / 2 - .08f })
            Box(lower, new Vector3(width - .22f, .16f, .16f), new Vector3(0, .26f, z), frame);
        upper = Pivot(gauge, Vector3.Zero);
        foreach (float z in new[] { -length / 2 + .08f, length / 2 - .08f }) {
            foreach (float x in new[] { -width / 2 + .05f, width / 2 - .05f })
                Box(upper, new Vector3(.10f, height - .30f, .10f), new Vector3(x, (height + .30f) / 2, z), measure);
            Box(upper, new Vector3(width, .10f, .10f), new Vector3(0, height - .05f, z), measure);
        }
        Box(upper, new Vector3(width, .12f, .14f), new Vector3(0, 1, -length / 2 + .07f), measure);
        if (scene is not ("haul" or "run" or "worker")) world.Workshops.Work(workshop, world.Me, scene == "frame" ? StepSeconds * .82f : StepSeconds);
        if (scene == "fitting") world.Workshops.Work(workshop, world.Me, StepSeconds * .5f);
        if (scene is "checkout" or "outside" or "blocked") {
            world.Workshops.Work(workshop, world.Me, StepSeconds);
            if (scene == "blocked") world.Add(ThingKind.Crate, workshop.ToWorld(WorkshopSite.Checkout));
            else world.Workshops.Work(workshop, world.Me, scene == "checkout" ? Workshops.CheckoutSeconds * .75f : Workshops.CheckoutSeconds);
        }
        ShowFrame();
        if (scene == "outside" && !ReleaseGauge()) throw new InvalidOperationException("The clearance gauge should check out at the end of the apron.");
    }

    private bool ReleaseGauge() {
        return world.Workshops.Release(workshop, at => {
            gauge!.Reparent(view);
            gauge.GlobalPosition = WorldView.To3(at, world.WalkingHeight(at));
            return true;
        });
    }

    private void ShowFrame() {
        if (lower != null) lower.Visible = workshop.WorkshopWork is { Step: >= 1 } or { Step: 0, Progress: >= WorkshopRoute.Fitted };
        if (upper != null) upper.Visible = workshop.WorkshopWork is { Step: >= 2 } or { Step: 1, Progress: >= WorkshopRoute.Fitted };
    }
}
