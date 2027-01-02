using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The Workshop's floor, shelves, work spots and straight checkout route, measured in metres before rotation.</summary>
public static class WorkshopSite {
    public const float HalfWidth = 3.7f, HalfLength = 4.25f, OpeningHalfWidth = 2.1f, OpeningHeight = 3.05f;
    public const float CheckoutDepth = 7.2f, MaxAssemblyWidth = 3.2f, MaxAssemblyLength = 4.8f, MaxAssemblyHeight = 2.6f;
    internal const float FloorTop = .023f, ShelfTop = .84f, PostFooting = .08f;
    public static readonly Vector2 WorkStand = new(-1.95f, .2f), IntakeStand = new(-2.08f, -1.78f), Checkout = new(0, CheckoutDepth);
    internal static readonly Rect2 Floor = new(-HalfWidth, -HalfLength, HalfWidth * 2, HalfLength * 2);
    internal static readonly Rect2 Apron = new(-OpeningHalfWidth, HalfLength, OpeningHalfWidth * 2, CheckoutDepth + MaxAssemblyLength / 2 - HalfLength);
    internal static readonly Rect2 ReceivingShelf = new(-3.38f, -2.8f, .92f, 1.8f);
    internal static readonly Rect2 BackWall = new(-3.5f, -4.17f, 7, .21f);
    internal static readonly Rect2 SideWall = new(-3.54f, -4.12f, .22f, 8.16f);
    internal static readonly Rect2[] Posts = [
        Post(-3.43f, -4.02f), Post(3.43f, -4.02f), Post(-3.43f, .05f), Post(3.43f, .05f),
        Post(-OpeningHalfWidth - .14f, 4.02f), Post(OpeningHalfWidth + .14f, 4.02f)
    ];
    private static Rect2 Post(float x, float z) => new(x - .14f, z - .14f, .28f, .28f);

    internal static bool Blocks(Thing workshop, Vector2 point) {
        var offset = point - workshop.Pos;
        if (MathF.Abs(offset.X) > HalfLength + CaveMap.BodyRadius || MathF.Abs(offset.Y) > HalfLength + CaveMap.BodyRadius) return false;
        var local = offset.Rotated(-workshop.Rotation);
        if (!Floor.Grow(CaveMap.BodyRadius).HasPoint(local)) return false;
        if (Touches(ReceivingShelf, local, CaveMap.BodyRadius) || Touches(BackWall, local, CaveMap.BodyRadius)
            || Touches(SideWall, local, CaveMap.BodyRadius)) return true;
        foreach (var post in Posts) if (Touches(post.Grow(PostFooting), local, CaveMap.BodyRadius)) return true;
        return false;
    }

    /// <summary>Whether a worker's straight leg crosses the clearance around a wall, a post or the shelf.</summary>
    internal static bool BlocksSegment(Thing workshop, Vector2 from, Vector2 to) {
        var a = (from - workshop.Pos).Rotated(-workshop.Rotation);
        var b = (to - workshop.Pos).Rotated(-workshop.Rotation);
        var min = a.Min(b);
        var max = a.Max(b);
        var step = b - a;
        var normal = step.Orthogonal();
        const float radius = CaveMap.BodyRadius;
        bool HitsCorner(Vector2 corner) {
            var offset = corner - a;
            float t = step == Vector2.Zero ? 0 : Mathf.Clamp(offset.Dot(step) / step.LengthSquared(), 0, 1);
            return (offset - step * t).LengthSquared() <= radius * radius;
        }
        bool Crosses(Rect2 box) {
            if (min.X > box.End.X + radius || max.X < box.Position.X - radius ||
                min.Y > box.End.Y + radius || max.Y < box.Position.Y - radius) return false;
            // Match the round clearance in Blocks. A square corner can trap a hauler standing just outside the wall.
            if (Touches(box, a, radius) || Touches(box, b, radius)) return true;
            if (min.X <= box.End.X && max.X >= box.Position.X && min.Y <= box.End.Y && max.Y >= box.Position.Y
                && MathF.Abs((box.GetCenter() - a).Dot(normal)) <= box.Size.Dot(normal.Abs()) / 2) return true;
            return HitsCorner(box.Position) || HitsCorner(box.End) || HitsCorner(new(box.Position.X, box.End.Y))
                || HitsCorner(new(box.End.X, box.Position.Y));
        }
        if (!Crosses(Floor)) return false;
        if (Crosses(ReceivingShelf) || Crosses(BackWall) || Crosses(SideWall)) return true;
        foreach (var post in Posts) if (Crosses(post.Grow(PostFooting))) return true;
        return false;
    }

    internal static bool Touches(Rect2 box, Vector2 point, float radius) =>
        (point - point.Clamp(box.Position, box.End)).LengthSquared() <= radius * radius;

    internal static bool UsesFloor(Thing workshop, Vector2 point, float radius = 0) =>
        Touches(Floor, (point - workshop.Pos).Rotated(-workshop.Rotation), radius);

    internal static bool Reserves(Vector2 at, float rotation, Vector2 point, float radius) {
        var local = (point - at).Rotated(-rotation);
        return Touches(Floor, local, radius) || Touches(Apron, local, radius);
    }

    internal static bool Overlaps(Vector2 at, float rotation, Thing other) => other.Kind == ThingKind.MountainStairs
        ? OverlapsStairs(at, rotation, MountainStairSegment.Of(other)) : Overlaps(at, rotation, other.Kind, other.Pos, other.Rotation, other.IsResource);

    internal static bool OverlapsStairs(Vector2 at, float rotation, MountainStairSegment stairs) {
        const float room = MountainStairSegment.HalfWidth + .3f;
        for (int tread = 0; tread <= MountainStairSegment.Treads; tread++)
            if (Reserves(at, rotation, stairs.At(tread * MountainStairSegment.TreadDepth), room)) return true;
        return false;
    }

    internal static bool Overlaps(Vector2 at, float rotation, ThingKind kind, Vector2 other, float otherRotation, bool resource = false) {
        if (kind == ThingKind.Workshop) {
            var floor = OnMap(other, otherRotation, Floor);
            var apron = OnMap(other, otherRotation, Apron);
            return Overlaps(at, rotation, floor) || Overlaps(at, rotation, apron);
        }
        if (kind == ThingKind.Tent) return Overlaps(at, rotation, Tent.RoofAt(other));
        if (Construction.IsZone(kind)) {
            var half = Vector2.One * World.Footprint(kind);
            return Overlaps(at, rotation, new Rect2(other - half, 2 * half));
        }
        if (kind == ThingKind.Pier) return PierSite.OverlapsSite(other, otherRotation, at, ThingKind.Workshop, rotation);
        float room = resource ? Construction.ResourceRoom : World.Footprint(kind);
        if (Reserves(at, rotation, other, room)) return true;
        if (kind == ThingKind.BeehiveCokeOven)
            return Reserves(at, rotation, other + BeehiveCokeOven.LoadingStand.Rotated(otherRotation), CaveMap.BodyRadius)
                || Reserves(at, rotation, other + CokeOvenWindow.Stand.Rotated(otherRotation), CaveMap.BodyRadius);
        if (kind != ThingKind.Reinforced) return false;
        return Reserves(at, rotation, other + World.BellowsFootprintOffset.Rotated(otherRotation), World.BellowsFootprintRadius)
            || Reserves(at, rotation, other + World.BellowsStand.Rotated(otherRotation), CaveMap.BodyRadius)
            || Reserves(at, rotation, other + GlassBlowing.BlowStand.Rotated(otherRotation), CaveMap.BodyRadius);
    }

    internal static bool Overlaps(Vector2 at, float rotation, Rect2 worldBox) =>
        OnMap(at, rotation, Floor).Intersects(worldBox, includeBorders: true) ||
        OnMap(at, rotation, Apron).Intersects(worldBox, includeBorders: true);

    /// <summary>The axis-aligned bounds of a site rectangle after a legal quarter turn.</summary>
    internal static Rect2 OnMap(Vector2 at, float rotation, Rect2 box) {
        var a = at + box.Position.Rotated(rotation);
        var b = at + box.End.Rotated(rotation);
        return new Rect2(a.Min(b), (b - a).Abs());
    }

    internal static bool GroundFits(World world, Vector2 at, float rotation, Rect2 area) {
        float height = world.WalkingHeight(at);
        int across = (int)MathF.Ceiling(area.Size.X * 2), along = (int)MathF.Ceiling(area.Size.Y * 2);
        for (int x = 0; x <= across; x++)
            for (int z = 0; z <= along; z++) {
                var local = area.Position + area.Size * new Vector2(x / (float)across, z / (float)along);
                var point = at + local.Rotated(rotation);
                if (!Terrain.OnMap(Terrain.TileAt(point)) || !world.GroundOpen(point) || Terrain.Sea(point)
                    || Terrain.InLake(point, Construction.ShoreRoom) || BadlandsTerrain.InWater(point)
                    || MathF.Abs(world.WalkingHeight(point) - height) > .08f) return false;
            }
        return true;
    }
}
