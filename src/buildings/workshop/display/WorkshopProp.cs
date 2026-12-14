using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The Workshop receiving shelf and the moving assembly beneath the hoist.</summary>
internal sealed class WorkshopProp : Prop {
    private static readonly Material stripe = Mat("c8a165", .88f);
    private static readonly Material parcel = Mat("a07b4f", .88f);
    private static readonly Dictionary<string, Mesh> parts = new(StringComparer.Ordinal);
    private readonly MeshInstance3D[] shelf = new MeshInstance3D[Workshops.ShelfSlots];
    private readonly MeshInstance3D component;
    private readonly string?[] shelfItems = new string?[Workshops.ShelfSlots];
    private string? componentItem;
    private SteamEngineShape? steamEngine;

    internal readonly Node3D AssemblyMount;
    private static readonly Aabb floorPick = new(new Vector3(-WorkshopSite.HalfWidth, -.1f, -WorkshopSite.HalfLength),
        new Vector3(2 * WorkshopSite.HalfWidth, .16f, 2 * WorkshopSite.HalfLength));
    private static readonly Aabb[] fittings = [
        new(new Vector3(-3.68f, 2.55f, -4.25f), new Vector3(7.36f, .45f, 2.02f)),
        new(new Vector3(-3.68f, 2.76f, -2.23f), new Vector3(1.84f, .38f, 1.48f)),
        new(new Vector3(-2.59f, WorkshopSite.OpeningHeight, 3.875f), new Vector3(5.18f, .26f, .29f)),
        new(new Vector3(-3.66f, WorkshopShape.GantryHeight - .03f, -.105f), new Vector3(7.32f, .38f, .31f)),
        new(new Vector3(1.96f, 1.92f, -.17f), new Vector3(.54f, 1.8f, .44f)),
        new(new Vector3(-3.5f, 0, -4.17f), new Vector3(7, 2, .21f)),
        new(new Vector3(-3.54f, 0, -4.12f), new Vector3(.22f, 1.1f, 8.16f)),
        new(new Vector3(-3.52f, 1.1f, .46f), new Vector3(.36f, .7f, 3.18f))
    ];

    internal WorkshopProp() {
        WorkshopShape.Build(Body);
        for (int i = 0; i < shelf.Length; i++) shelf[i] = Piece(WorkshopRoute.Shelf(i));
        component = Piece(Vector3.Zero);
        AssemblyMount = Pivot(Body, Vector3.Zero);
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
            // Leave room for all five shelf pieces and a sixth component moving into the bay.
            if (mesh.GetFaces().Length / 3 > 162) mesh = Parcel();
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

    internal void Sync(Thing thing, Workshops workshops, bool live, ActorRig? builder = null) {
        var slots = thing.Inventory.Layout;
        for (int i = 0; i < shelf.Length; i++)
            ShowPiece(shelf[i], live && i < slots.Count && slots[i].Item != "" ? Item.KindOf(slots[i].Item) : null, ref shelfItems[i]);
        var work = live ? thing.WorkshopWork : null;
        var project = work == null ? null : workshops.Project(thing);
        if (work?.Project == SteamEngines.Item) {
            steamEngine ??= new SteamEngineShape(AssemblyMount);
            steamEngine.ShowCompletedSteps(work.Step);
        } else steamEngine?.ShowCompletedSteps(-1);
        if (work == null || project == null) { ShowPiece(component, null, ref componentItem); AssemblyMount.Visible = false; return; }
        AssemblyMount.Visible = true;
        AssemblyMount.Position = WorkshopWorkView.Mount(work, project);
        var step = work.ComponentSlot.HasValue ? workshops.Step(thing) : null;
        ShowPiece(component, builder != null || work.Progress >= WorkshopRoute.Fitted ? step?.Component : null, ref componentItem);
        if (builder == null && componentItem == null) return;
        var motion = WorkshopWorkView.At(work, project);
        component.Transform = motion.Piece;
        if (builder == null) return;
        builder.Root.GlobalTransform = Body.GlobalTransform * motion.Root;
        motion.Apply(builder);
    }

    internal bool Pick(Vector3 origin, Vector3 direction, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        origin = into * origin;
        direction = into.Basis * direction;
        WorldView.RayBox(origin, direction, floorPick, out distance);
        foreach (var fitting in fittings)
            if (WorldView.RayBox(origin, direction, fitting, out float hit)) distance = Math.Min(distance, hit);
        foreach (var post in WorkshopSite.Posts) {
            float height = WorkshopShape.PostHeight(post.GetCenter().Y);
            var bounds = new Aabb(new Vector3(post.Position.X, 0, post.Position.Y), new Vector3(post.Size.X, height, post.Size.Y));
            if (WorldView.RayBox(origin, direction, bounds, out float hit)) distance = Math.Min(distance, hit);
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
