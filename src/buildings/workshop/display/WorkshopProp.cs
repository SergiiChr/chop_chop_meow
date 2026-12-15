using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A timber Workshop with a roof over the receiving shelf and an open view of the assembly bay.</summary>
internal sealed class WorkshopProp : Prop {
    private static readonly Material concrete = Mat("777876", .92f, surface: Surface.Stone);
    private static readonly Material join = Mat("545954", .93f);
    private static readonly Material timber = Mat("806347", .89f, surface: Surface.Wood);
    private static readonly Material wall = Mat("a0825e", .87f, surface: Surface.Wood);
    private static readonly Material metal = Metal("4c5856", .62f, .26f);
    private static readonly Material edge = Metal("778986", .48f, .32f);
    private static readonly Material stripe = Mat("c8a165", .88f);
    private static readonly Material parcel = Mat("a07b4f", .88f);
    private static readonly Dictionary<string, Mesh> parts = new(StringComparer.Ordinal);
    private readonly MeshInstance3D[] shelf = new MeshInstance3D[Workshops.ShelfSlots];
    private readonly MeshInstance3D component;
    private readonly string?[] shelfItems = new string?[Workshops.ShelfSlots];
    private string? componentItem;
    private float checkout;

    internal readonly Node3D AssemblyMount;
    private readonly SteamEngineShape steamEngine, carriedEngine;
    private readonly AutomatonShape automaton;
    private (Node3D Mount, SteamCarShape Shape)? steamCar;
    private static readonly Aabb floorPick = new(new Vector3(-WorkshopSite.HalfWidth, -.1f, -WorkshopSite.HalfLength),
        new Vector3(2 * WorkshopSite.HalfWidth, .16f, 2 * WorkshopSite.HalfLength));
    private static readonly Aabb roofPick = new(new Vector3(-3.67f, 2.28f, -4.33f), new Vector3(1.38f, .44f, 8.61f));
    private static readonly Aabb headerPick = new(new Vector3(-2.34f, WorkshopSite.OpeningHeight, 3.885f), new Vector3(4.68f, .21f, .27f));

    internal WorkshopProp() {
        Pad(WorkshopSite.Floor, -.10f, WorkshopSite.FloorTop, concrete);
        for (int i = -1; i <= 1; i++) {
            Box(Body, new Vector3(.018f, .006f, 8.48f), new Vector3(i * 1.85f, .025f, 0), join);
            Box(Body, new Vector3(7.38f, .006f, .018f), new Vector3(0, .025f, i * 2.12f), join);
        }
        foreach (float x in (ReadOnlySpan<float>)[-1.73f, 1.73f])
            for (int z = -3; z <= 5; z++)
                Box(Body, new Vector3(.075f, .008f, .52f), new Vector3(x, .029f, z * .72f), stripe);

        Pad(WorkshopSite.BackWall, 0, 1.36f, wall);
        Pad(WorkshopSite.SideWall, 0, 1.05f, wall);
        for (int i = 1; i < 5; i++) {
            Box(Body, new Vector3(7, .016f, .018f), new Vector3(0, i * .25f, -4.06f), timber);
            Box(Body, new Vector3(.018f, .016f, 8.1f), new Vector3(-3.32f, i * .24f, -.04f), timber);
        }
        foreach (var post in WorkshopSite.Posts) {
            bool door = post.GetCenter().Y > 3;
            Pad(post.Grow(WorkshopSite.PostFooting), 0, .16f, concrete);
            Pad(post, .16f, door ? WorkshopSite.OpeningHeight + .20f : 2.61f, timber);
            Pad(post.Grow(.012f), .23f, .38f, metal);
        }
        Box(Body, new Vector3(4.68f, .21f, .27f), new Vector3(0, WorkshopSite.OpeningHeight + .105f, 4.02f), timber);
        foreach (float x in (ReadOnlySpan<float>)[-2.04f, 2.04f]) {
            Box(Body, new Vector3(.5f, .13f, .13f), new Vector3(x, 2.91f, 4.02f), timber,
                new Vector3(0, 0, MathF.CopySign(45, x)));
            Box(Body, new Vector3(.15f, .43f, .018f), new Vector3(MathF.CopySign(2.24f, x), 2.64f, 4.17f), stripe);
        }

        Box(Body, new Vector3(.18f, .18f, 8.36f), new Vector3(-3.43f, 2.52f, -.04f), timber);
        Box(Body, new Vector3(.16f, .17f, 8.36f), new Vector3(-2.43f, 2.35f, -.04f), timber);
        foreach (float z in (ReadOnlySpan<float>)[-3.94f, .04f, 3.86f])
            Box(Body, new Vector3(1.19f, .14f, .16f), new Vector3(-2.95f, 2.46f, z), timber, new Vector3(0, 0, -10));
        for (int i = 0; i < 14; i++) {
            float x = -3.65f + i * .094f;
            Box(Body, new Vector3(.097f, .04f, 8.58f), new Vector3(x, 2.65f - i * .015f, -.03f), i % 2 == 0 ? metal : edge,
                new Vector3(0, 0, -10));
        }

        Pad(WorkshopSite.ReceivingShelf, WorkshopSite.ShelfTop - .09f, WorkshopSite.ShelfTop, timber);
        Pad(WorkshopSite.ReceivingShelf.Grow(-.045f), .36f, .44f, wall);
        foreach (float x in (ReadOnlySpan<float>)[-3.3f, -2.54f])
            foreach (float z in (ReadOnlySpan<float>)[-2.72f, -1.08f])
                Box(Body, new Vector3(.10f, .77f, .10f), new Vector3(x, .41f, z), metal);
        for (int i = 0; i < shelf.Length; i++) {
            int across = i % 2, along = i / 2;
            shelf[i] = Piece(new Vector3(-3.13f + across * .39f, WorkshopSite.ShelfTop + .008f, -2.49f + along * .56f));
        }
        component = Piece(Vector3.Zero);
        AssemblyMount = Pivot(Body, Vector3.Zero);
        steamEngine = new SteamEngineShape(AssemblyMount);
        steamEngine.ShowCompletedSteps(-1);
        automaton = new AutomatonShape(AssemblyMount);
        automaton.ShowCompletedSteps(-1);
        carriedEngine = new SteamEngineShape(Body);
        carriedEngine.Root.Hide();
    }

    private void Pad(Rect2 rectangle, float bottom, float top, Material material) {
        var center = rectangle.GetCenter();
        Box(Body, new Vector3(rectangle.Size.X, top - bottom, rectangle.Size.Y), new Vector3(center.X, (top + bottom) / 2, center.Y), material);
    }

    private MeshInstance3D Piece(Vector3 at) {
        var piece = new MeshInstance3D { Position = at, Visible = false };
        Body.AddChild(piece);
        return piece;
    }

    private static void ShowPiece(MeshInstance3D piece, string? item, ref string? previous) {
        if (item == previous) return;
        previous = item;
        piece.Visible = item != null;
        if (item == null) return;
        if (!parts.TryGetValue(item, out var mesh)) {
            mesh = ItemShape.Has(item) ? ItemShape.Piece(item) : Parcel();
            if (mesh.GetFaces().Length > 600 && item is not (SteamEngines.Cylinder or SteamEngines.Flywheel)) mesh = Parcel();
            parts[item] = mesh;
        }
        piece.Mesh = mesh;
    }

    private static ArrayMesh? parcelMesh;
    private static ArrayMesh Parcel() {
        if (parcelMesh != null) return parcelMesh;
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        using var box = new BoxMesh { Size = new Vector3(.24f, .16f, .32f) };
        surface.AppendFrom(box, 0, new Transform3D(Basis.Identity, new Vector3(0, .08f, 0)));
        surface.SetMaterial(parcel);
        return parcelMesh = surface.Commit();
    }

    internal void Sync(Thing thing, Workshops workshops, bool live) {
        var slots = thing.Inventory.Layout;
        for (int i = 0; i < shelf.Length; i++)
            ShowPiece(shelf[i], live && i < slots.Count && slots[i].Item != "" ? Item.KindOf(slots[i].Item) : null, ref shelfItems[i]);
        var work = live ? thing.WorkshopWork : null;
        var project = work == null ? null : workshops.Project(thing);
        var step = work?.ComponentSlot is int slot && (uint)slot < Workshops.ShelfSlots ? workshops.Step(thing) : null;
        bool fitEngine = step?.Component == SteamEngines.Item;
        int engineSteps = work?.Project == SteamEngines.Item ? work.Step : -1;
        steamEngine.ShowCompletedSteps(engineSteps);
        automaton.ShowCompletedSteps(work?.Project == Automatons.Project ? work.Step : -1);
        carriedEngine.Root.Hide();
        bool assemblingCar = work?.Project == SteamCarAssembly.Project;
        if (assemblingCar && steamCar == null) {
            var mount = Pivot(AssemblyMount, Vector3.Zero);
            steamCar = (mount, new SteamCarShape(mount, inWorkshop: true));
        } else if (!assemblingCar && steamCar is { } finished) {
            finished.Mount.Hide();
            finished.Mount.QueueFree();
            steamCar = null;
        }
        if (work == null || project == null) { ShowPiece(component, null, ref componentItem); AssemblyMount.Visible = false; checkout = 0; return; }
        AssemblyMount.Visible = true;
        var at = Workshops.AssemblyOffset(work, project);
        AssemblyMount.Position = new Vector3(at.X, 0, at.Y);
        if (steamCar is { } car) {
            bool fitted = work.Step >= SteamCarAssembly.EngineFitted;
            car.Shape.Stage(work.Step, fitted);
            float distance = fitted ? work.Progress * WorkshopSite.CheckoutDepth : 0;
            if (distance > checkout) car.Shape.Move(distance - checkout, 0, 0);
            checkout = distance;
        }
        const float transferShare = .45f;
        ShowPiece(component, fitEngine ? null : step?.Component, ref componentItem);
        if (step == null || work.ComponentSlot is not int movingSlot) return;
        float share = Math.Min(1, work.Progress / transferShare);
        var start = shelf[movingSlot].Position;
        var position = start.Lerp(step.ComponentAt, share) + Vector3.Up * (.25f * Mathf.Sin(Mathf.Pi * share));
        if (fitEngine) {
            carriedEngine.Root.Position = position;
            carriedEngine.Root.Scale = Vector3.One * (assemblingCar ? Mathf.Lerp(.42f, 1, share) : 1);
            carriedEngine.Root.Show();
        } else component.Position = position;
    }

    internal void PoseOperator(ActorRig rig, WorkshopWork work) {
        float share = Mathf.SmoothStep(0, .05f, work.Progress) * (1 - Mathf.SmoothStep(.94f, 1, work.Progress));
        float lift = .055f * Mathf.Sin(work.Progress * Mathf.Tau * 4);
        float height = work.Step == 2 ? .99f : .67f;
        // The work spot is alongside the mounting rail. Hands reach the near edge of the assembly.
        var left = Body.ToGlobal(new Vector3(-.58f, height, .43f));
        var right = Body.ToGlobal(new Vector3(-.54f, height + lift, -.03f));
        var facing = Body.GlobalBasis.X;
        rig.Root.GlobalRotation = new Vector3(0, ActorAnimation.Yaw(new Vector2(facing.X, facing.Z), 0), 0);
        var standing = rig.ShownPose;
        var fittingPose = ActorAnimation.OnFeet(new Pose(Lean: 24, Head: 18, Hips: .70f), .07f, -.07f);
        rig.Show(Pose.Lerp(standing, fittingPose, share), null, false);
        rig.ReachGripPair(rig.Root.ToLocal(left), rig.Root.ToLocal(right), share);
    }

    internal bool Pick(Vector3 origin, Vector3 direction, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        origin = into * origin;
        direction = into.Basis * direction;
        WorldView.RayBox(origin, direction, floorPick, out distance);
        if (WorldView.RayBox(origin, direction, roofPick, out float hit)) distance = Math.Min(distance, hit);
        if (WorldView.RayBox(origin, direction, headerPick, out hit)) distance = Math.Min(distance, hit);
        foreach (var post in WorkshopSite.Posts) {
            float height = post.Position.Y > 3 ? WorkshopSite.OpeningHeight + .20f : 2.61f;
            var bounds = new Aabb(new Vector3(post.Position.X, 0, post.Position.Y), new Vector3(post.Size.X, height, post.Size.Y));
            if (WorldView.RayBox(origin, direction, bounds, out hit)) distance = Math.Min(distance, hit);
        }
        return distance < float.MaxValue;
    }

    internal void ShowCheckoutOutline() {
        var apron = WorkshopSite.Apron;
        foreach (float edge in (ReadOnlySpan<float>)[apron.Position.X, apron.End.X])
            Box(Body, new Vector3(.08f, .012f, apron.Size.Y), new Vector3(edge, .02f, apron.GetCenter().Y), stripe);
        Box(Body, new Vector3(apron.Size.X, .012f, .08f), new Vector3(0, .02f, apron.End.Y), stripe);
    }
}
