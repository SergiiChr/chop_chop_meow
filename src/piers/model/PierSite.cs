using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The shore anchor and working spots shared by placement, walking and the Pier model.</summary>
public static class PierSite {
    public const float ShoreFacing = -Mathf.Pi / 4, DeckHeight = .67f, LaunchDistance = 3.6f;
    internal const int StairCount = 3;
    internal const float ApproachDepth = -2.15f;
    internal const float StairWidth = 2.22f, StairDepth = .20f, StairThickness = .17f;
    internal static readonly Rect2 MainDeck = new(-4.4f, -1.4f, 5.6f, 6.24f), WestApron = new(-4.4f, 4.84f, 1.12f, .36f),
        Finger = new(-1.68f, 4.84f, 2.88f, 7.76f);
    public static readonly Vector2 Shed = new(-2.5f, 3);

    /// <summary>Metres from a spot to the nearest of the Pier's deck and its finger out to sea, or zero on them.</summary>
    internal static float DistanceTo(Thing pier, Vector2 at) {
        var local = (at - pier.Pos).Rotated(-pier.Rotation);
        return Math.Min(Outside(MainDeck, local), Outside(Finger, local));

        static float Outside(Rect2 deck, Vector2 point) => point.DistanceTo(point.Clamp(deck.Position, deck.End));
    }
    public static Vector2 Snap(Vector2 at) {
        float across = Terrain.Across(at);
        return Terrain.Point(Terrain.Waterline(across) - Terrain.LowTideShift, across);
    }

    public static float RotationAt(Vector2 anchor) {
        float across = Terrain.Across(anchor);
        float tangent = (Terrain.Waterline(across + .5f) - Terrain.Waterline(across - .5f));
        return ShoreFacing + Mathf.Atan(tangent);
    }

    // Shore clearance includes the stairs and the water at the outer end of the deck.
    private static readonly Rect2 Site = new Rect2(MainDeck.Position.X, -1.7f, MainDeck.Size.X, Finger.End.Y + 1.7f).Grow(.4f);

    /// <summary>The room the Pier leaves around another structure, whichever site is marked first.</summary>
    internal static bool OverlapsSite(Vector2 anchor, float rotation, Vector2 at, ThingKind kind, float structureRotation) {
        if (kind == ThingKind.Workshop)
            return RectOverlaps(anchor, rotation, Site, WorkshopSite.OnMap(at, structureRotation, WorkshopSite.Floor))
                || RectOverlaps(anchor, rotation, Site, WorkshopSite.OnMap(at, structureRotation, WorkshopSite.Apron));
        float extent = World.Footprint(kind);
        if (Construction.IsZone(kind) || kind == ThingKind.Tent) return SquareOverlaps(anchor, rotation, Site, at, extent);
        if (Site.Grow(extent).HasPoint((at - anchor).Rotated(-rotation))) return true;
        if (kind == ThingKind.BeehiveCokeOven) {
            var stand = at + BeehiveCokeOven.LoadingStand.Rotated(structureRotation);
            var window = at + CokeOvenWindow.Stand.Rotated(structureRotation);
            var clearance = Site.Grow(CaveMap.BodyRadius);
            return clearance.HasPoint((stand - anchor).Rotated(-rotation)) || clearance.HasPoint((window - anchor).Rotated(-rotation));
        }
        if (kind != ThingKind.Reinforced) return false;
        var bellows = at + World.BellowsFootprintOffset.Rotated(structureRotation);
        return Site.Grow(World.BellowsFootprintRadius).HasPoint((bellows - anchor).Rotated(-rotation));
    }

    public static Vector2 Seaward(Thing pier) => new Vector2(0, 1).Rotated(pier.Rotation);
    public static Vector2 ToWorld(Thing pier, Vector2 local) => pier.ToWorld(local);
    public static Vector2 Approach(Thing pier) => ToWorld(pier, new Vector2(Shed.X, ApproachDepth));
    internal static Vector2 ConstructionTarget(Thing pier) => ToWorld(pier, new Vector2(-2.5f, -.85f));
    public static Vector2 Door(Thing pier) => ToWorld(pier, new Vector2(-2.5f, .8f));
    internal static readonly Vector2 BuildSpot = new(-3.4f, 3);
    public static Vector2 BuildStand(Thing pier) => ToWorld(pier, BuildSpot);
    internal const float Release = .73f;
    internal static float SlipSpeed => LaunchDistance / ((1 - Release / 2) * Piers.BoatSeconds(BoatStage.Launch));

    // The hull gathers speed under the builder's hands and keeps that speed when the palms come away.
    internal static float PushDistance(float progress) {
        float distance = progress < Release ? progress * progress / (2 * Release) : progress - Release / 2;
        return LaunchDistance * distance / (1 - Release / 2);
    }

    internal static readonly Vector2 OpenDeck = new(-.2f, 3.55f);
    internal static Vector2 PushStand(float progress) => new(Shed.X, 1.13f + PushDistance(progress));

    public static Vector2 BuilderStand(Thing pier) => pier.BoatStage switch {
        BoatStage.Keel => ToWorld(pier, BuildSpot + Vector2.Down * BoatRibs.At(pier.BoatProgress).Along),
        BoatStage.Launch => ToWorld(pier, PushStand(pier.BoatProgress)),
        _ => BuildStand(pier)
    };

    internal static float StairCenter(int step) => -1.47f - step * .18f;
    internal static float StairTop(int step) => DeckHeight - .191f * (step + 1) + StairThickness / 2;

    internal static float? Height(Thing pier, Vector2 at) {
        var local = (at - pier.Pos).Rotated(-pier.Rotation);
        if (MainDeck.HasPoint(local) || WestApron.HasPoint(local) || Finger.HasPoint(local)) return DeckHeight;
        if (Mathf.Abs(local.X - Shed.X) > StairWidth / 2) return null;
        for (int step = 0; step < StairCount; step++)
            if (Mathf.Abs(local.Y - StairCenter(step)) <= StairDepth / 2) return StairTop(step);
        return null;
    }

    private static readonly Rect2 Stairs = new(Shed.X - StairWidth / 2, StairCenter(StairCount - 1) - StairDepth / 2,
        StairWidth, StairCenter(0) - StairCenter(StairCount - 1) + StairDepth);

    internal const float SlipStart = 1.51f, SlipCrest = 4.49f, SlipFoot = 5.85f, SlipRailWidth = .085f;
    internal const float SlipRailCrestRise = .034f, SlipRailFootHeight = -.095f;
    internal const float SlipTieWidth = 1.52f, SlipTieDepth = .135f;
    private static readonly float[] slipRailX = [-2.86f, -2.14f], slipTieZ = [1.78f, 3.1f, 4.25f, 4.96f, 5.45f, 5.78f];
    internal static System.ReadOnlySpan<float> SlipRailX => slipRailX;
    internal static System.ReadOnlySpan<float> SlipTieZ => slipTieZ;

    private static readonly Rect2[] rubRails = [
        Centered(new(1.215f, (Finger.End.Y - 1.4f) / 2), new(.09f, Finger.End.Y + 1.31f)),
        Centered(new(-.23f, Finger.End.Y - .015f), new(2.90f, .09f))
    ];
    internal static System.ReadOnlySpan<Rect2> RubRails => rubRails;
    // Rub rails and the cradle are boat obstacles, not walking surfaces or sand footprints.
    private static readonly Rect2[] deckObstacles = [MainDeck, WestApron, Finger, Stairs, .. rubRails];

    /// <summary>The deck and its steps projected onto the world map at a snapped shore anchor.</summary>
    internal static Rect2 FootprintAt(Vector2 anchor) {
        float rotation = RotationAt(anchor);
        var bounds = new Rect2(anchor, Vector2.Zero);
        foreach (var part in deckObstacles) {
            bounds = bounds.Expand(anchor + part.Position.Rotated(rotation));
            bounds = bounds.Expand(anchor + part.End.Rotated(rotation));
            bounds = bounds.Expand(anchor + new Vector2(part.Position.X, part.End.Y).Rotated(rotation));
            bounds = bounds.Expand(anchor + new Vector2(part.End.X, part.Position.Y).Rotated(rotation));
        }
        return bounds;
    }
    private static readonly Rect2[] boatObstacles = BoatObstacleParts();
    internal static System.ReadOnlySpan<Rect2> BoatObstacles => boatObstacles;
    internal static int SlipObstacleStart => deckObstacles.Length;
    internal static readonly Rect2 BoatObstacleBounds = ObstacleBounds();

    private static Rect2 Centered(Vector2 center, Vector2 size) => new(center - size / 2, size);

    private static Rect2[] BoatObstacleParts() {
        var parts = new Rect2[deckObstacles.Length + slipRailX.Length + slipTieZ.Length];
        deckObstacles.CopyTo(parts, 0);
        int i = deckObstacles.Length;
        // The sloped rail's square end projects slightly beyond its centerline where it meets the water.
        var slope = new Vector2(SlipFoot - SlipCrest, DeckHeight + SlipRailCrestRise - SlipRailFootHeight).Normalized();
        float toe = SlipFoot + SlipRailWidth / 2 * slope.Y;
        foreach (float x in slipRailX) parts[i++] = new Rect2(x - SlipRailWidth / 2, SlipStart, SlipRailWidth, toe - SlipStart);
        foreach (float z in slipTieZ) parts[i++] = Centered(new(Shed.X, z), new(SlipTieWidth, SlipTieDepth));
        return parts;
    }

    private static Rect2 ObstacleBounds() {
        var bounds = MainDeck;
        foreach (var part in boatObstacles) bounds = bounds.Merge(part);
        return bounds;
    }

    internal static bool OverlapsBoatObstacles(Rect2 area) {
        foreach (var part in boatObstacles) if (area.Intersects(part)) return true;
        return false;
    }

    internal static bool CoversTile(Thing pier, Vector2 at) {
        bool Covers(Rect2 part) => SquareOverlaps(pier.Pos, pier.Rotation, part, at, .5f);
        return Covers(Stairs) || Covers(MainDeck) || Covers(WestApron) || Covers(Finger);
    }

    /// <summary>Tests a world-aligned square against a rotated rectangle on both sets of axes.</summary>
    private static bool SquareOverlaps(Vector2 anchor, float rotation, Rect2 part, Vector2 at, float halfSquare) =>
        RectOverlaps(anchor, rotation, part, new Rect2(at - Vector2.One * halfSquare, Vector2.One * (2 * halfSquare)));

    private static bool RectOverlaps(Vector2 anchor, float rotation, Rect2 part, Rect2 other) {
        var delta = other.GetCenter() - (anchor + part.GetCenter().Rotated(rotation));
        var half = part.Size / 2;
        var otherHalf = other.Size / 2;
        float sine = Mathf.Abs(Mathf.Sin(rotation)), cosine = Mathf.Abs(Mathf.Cos(rotation));
        var inPart = delta.Rotated(-rotation).Abs();
        return Mathf.Abs(delta.X) < otherHalf.X + half.X * cosine + half.Y * sine &&
            Mathf.Abs(delta.Y) < otherHalf.Y + half.X * sine + half.Y * cosine &&
            inPart.X < half.X + otherHalf.X * cosine + otherHalf.Y * sine &&
            inPart.Y < half.Y + otherHalf.X * sine + otherHalf.Y * cosine;
    }
}
