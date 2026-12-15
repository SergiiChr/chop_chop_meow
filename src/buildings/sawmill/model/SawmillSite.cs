using Godot;

namespace ChopChopMeow;

/// <summary>The whole Log's loading skids, carriage travel and working space before the Sawmill turns.</summary>
internal static class SawmillSite {
    internal const float HalfTrack = 3.53f, Travel = 1.88f, RailHeight = .65f, SkidHeight = .62f, BladeRadius = .36f;
    internal const float Footprint = 4.2f;
    internal static readonly Vector2 Intake = new(-Travel, 1.40f), Stand = new(.43f, 1.07f), Engine = new(.88f, -.96f), Output = new(2.23f, 1.30f);
    internal static readonly Vector2 RepairStand = new(-.34f, -.78f);
    internal static readonly Rect2 Reserved = new(-4.12f, -1.97f, 8.08f, 4.17f);
    internal static readonly Rect2 Blade = new(-BladeRadius - .05f, -.35f, (BladeRadius + .05f) * 2, .7f);
    internal static readonly Rect2 Drive = new(.21f, -1.56f, 1.39f, 1.18f);
    private static readonly Rect2 Frame = new(-HalfTrack, -.43f, HalfTrack * 2, .94f);
    private static readonly Rect2 Outfeed = new(1.27f, .99f, 1.92f, .62f);
    private static readonly Rect2 LoadingSkids = new(Reserved.Position.X, .36f, 4.12f, 1.18f);

    internal static CarryPose Delivery(Thing mill) => new(mill.ToWorld(Intake), mill.Rotation);

    internal static bool Blocks(Thing mill, Vector2 point) {
        var local = (point - mill.Pos).Rotated(-mill.Rotation);
        return Frame.HasPoint(local) || Drive.HasPoint(local) || Outfeed.HasPoint(local);
    }

    internal static bool Blocks(Thing mill, Vector2 from, Vector2 to) {
        var a = (from - mill.Pos).Rotated(-mill.Rotation);
        var b = (to - mill.Pos).Rotated(-mill.Rotation);
        var min = a.Min(b);
        var max = a.Max(b);
        var normal = (b - a).Orthogonal();
        return Crosses(Frame) || Crosses(Drive) || Crosses(Outfeed);

        bool Crosses(Rect2 box) => min.X <= box.End.X && max.X >= box.Position.X && min.Y <= box.End.Y && max.Y >= box.Position.Y
            && Mathf.Abs((box.GetCenter() - a).Dot(normal)) <= box.Size.Dot(normal.Abs()) / 2;
    }

    internal static bool Reserves(Vector2 at, float rotation, Vector2 spot, float margin) =>
        WorkshopSite.Touches(Reserved, (spot - at).Rotated(-rotation), margin);

    internal static bool ConflictsWithTent(Vector2 at, float rotation, Vector2 tent) {
        const float room = Tent.PostRadius + CaveMap.BodyRadius;
        foreach (var post in Tent.PostOffsets) {
            var local = (tent + post - at).Rotated(-rotation);
            if (WorkshopSite.Touches(Frame, local, room) || WorkshopSite.Touches(Drive, local, room)
                || WorkshopSite.Touches(Outfeed, local, room) || WorkshopSite.Touches(LoadingSkids, local, room)
                || Stand.DistanceSquaredTo(local) <= room * room || RepairStand.DistanceSquaredTo(local) <= room * room) return true;
        }
        return false;
    }

    internal static bool Overlaps(Vector2 at, float rotation, ThingKind kind, Vector2 other, float otherRotation, float margin) {
        var clear = WorkshopSite.OnMap(at, rotation, Reserved);
        if (kind == ThingKind.Workshop) return clear.Intersects(WorkshopSite.OnMap(other, otherRotation, WorkshopSite.Floor), includeBorders: true)
            || clear.Intersects(WorkshopSite.OnMap(other, otherRotation, WorkshopSite.Apron), includeBorders: true);
        if (kind == ThingKind.Sawmill) return clear.Intersects(WorkshopSite.OnMap(other, otherRotation, Reserved), includeBorders: true);
        if (Construction.IsZone(kind)) {
            var extent = Vector2.One * (World.Footprint(kind) + margin);
            return clear.Intersects(new Rect2(other - extent, extent * 2), includeBorders: true);
        }
        if (Reserves(at, rotation, other, margin)) return true;
        return kind == ThingKind.Reinforced &&
            (Reserves(at, rotation, other + World.BellowsFootprintOffset.Rotated(otherRotation), World.BellowsFootprintRadius)
                || Reserves(at, rotation, other + World.BellowsStand.Rotated(otherRotation), CaveMap.BodyRadius)
                || Reserves(at, rotation, other + GlassBlowing.BlowStand.Rotated(otherRotation), CaveMap.BodyRadius));
    }
}
