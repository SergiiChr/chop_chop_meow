using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The fixed landscape: a valley that opens onto the sea, with mountain ranges closing in from both sides toward its inland end and a lake in the middle.
/// The valley runs along the map's diagonal, so on screen the sea is at the bottom, the ranges on the left and right, and the inland end at the top.
/// </summary>
public static class Terrain {
    public const int Size = 216;
    // Declared first: the points below are built from these directions, and static fields initialise in order.
    /// <summary>Unit step down the valley toward the sea; caravans and errand runners set off this way.</summary>
    public static readonly Vector2 Seaward = new Vector2(1, 1).Normalized();
    /// <summary>Unit step across the valley toward the right-hand range on screen.</summary>
    public static readonly Vector2 Sideways = new Vector2(1, -1).Normalized();
    public static readonly Vector2 Spawn = new(129, 146);
    public static readonly Vector2 Lake = Point(160, 14);
    public const float LakeRadius = 15;
    /// <summary>The height of the lake's surface above the valley floor.</summary>
    public const float LakeLevel = .025f;
    /// <summary>Where the shore starts, measured along the valley; beyond it is sea.</summary>
    public const float CoastLine = 240;
    internal const float LowTideShift = -.8f;

    /// <summary>Distance from the inland corner along the valley.</summary>
    public static float Along(Vector2 p) => p.Dot(Seaward);
    /// <summary>Signed distance from the valley's middle line; positive is the right-hand range on screen.</summary>
    public static float Across(Vector2 p) => p.Dot(Sideways);
    public static Vector2 Point(float along, float across) => Seaward * along + Sideways * across;

    /// <summary>The map tile a point lies on: tiles are centred on whole coordinates, where buildings stand.</summary>
    public static Vector2I TileAt(Vector2 p) => new((int)MathF.Round(p.X), (int)MathF.Round(p.Y));
    public static bool OnMap(Vector2I tile) => (uint)tile.X < Size && (uint)tile.Y < Size;
    /// <summary>A tile's place in the map's rows, which maps of a value a tile and saves list it by.</summary>
    public static int TileIndex(Vector2I tile) => tile.Y * Size + tile.X;

    /// <summary>Half the valley's width at a point along it, on one side; the valley narrows inland.</summary>
    public static float HalfWidth(float along, float side) =>
        10 + .2f * along + 5 * MathF.Sin(along * .06f + side * 2) + 2.5f * MathF.Sin(along * .17f + side);
    public static float Coast(float across) => CoastLine + 5 * MathF.Sin(across * .07f) + 3 * MathF.Sin(across * .17f + 1.3f);

    /// <summary>How far inside the valley a point is from the foot of the nearer range; negative in the mountains.</summary>
    public static float FromMountains(Vector2 p) {
        float along = Along(p), across = Across(p);
        return Math.Min(HalfWidth(along, Math.Sign(across)) - Math.Abs(across), along - 14);
    }
    /// <summary>The sea's original waterline along the valley, from which the tide shifts the shore.</summary>
    public static float Waterline(float across) => Coast(across) - 1.2f;
    /// <summary>Distance out past the low-tide waterline, including its small wandering edge.</summary>
    public static float OutToSea(Vector2 p) => Along(p) - Waterline(Across(p)) + LowTideShift - SeaWander(p);
    /// <summary>Water beyond the beach's walkable edge, even when the tide is out.</summary>
    public static bool Sea(Vector2 p) => Sea(p, Across(p), LowTideShift);
    internal static bool Sea(Vector2 p, float across, float shift) {
        float distance = Along(p) - Waterline(across) + shift, wander = ShoreLook.Sand.Wander / 2;
        return distance > wander || distance > -wander && distance > SeaWander(p);
    }
    /// <summary>The coastal water shader's small deviations inland and out to sea from the waterline.</summary>
    private static float SeaWander(Vector2 p) {
        float lobes = MathF.Sin(p.X * .83f + p.Y * .37f) * MathF.Sin(p.Y * .61f - p.X * .29f);
        float bites = MathF.Sin(p.X * 2.7f + p.Y * 1.9f) * MathF.Sin(p.Y * 3.1f - p.X * 2.3f);
        return (lobes * .7f + bites * .3f) * ShoreLook.Sand.Wander / 2;
    }
    /// <summary>How far the drawn sand reaches inland from the line where the drawn sea meets it, from about 2 to 8 units.</summary>
    public static float SandWidth(float across) =>
        5.15f + 1.6f * MathF.Sin(across * .13f + .4f) + .9f * MathF.Sin(across * .41f) + .4f * MathF.Sin(across * 1.1f);
    /// <summary>The sandy strip along the shore, where nothing grows; grass may stand where the sand thins out inland.</summary>
    public static bool Beach(Vector2 p) => Along(p) > Waterline(Across(p)) - SandWidth(Across(p)) + 1.35f;
    /// <summary>The lake's irregular shore as a distance from its centre; the water and the walkable edge share it.</summary>
    public static float Shore(float angle) => LakeRadius * (.9f + .05f * MathF.Sin(angle * 3 + 1) + .04f * MathF.Sin(angle * 5 + 2.3f) + .05f * MathF.Sin(angle * 2 + .4f));
    public static bool InLake(Vector2 p, float margin = 0) {
        var offset = p - Lake;
        return offset.Length() < Shore(MathF.Atan2(offset.Y, offset.X)) + margin;
    }

    /// <summary>The dry collecting point on the lake's irregular shore in this direction.</summary>
    public static Vector2 WaterPoint(Vector2 from) {
        var offset = from - Lake;
        float angle = MathF.Atan2(offset.Y, offset.X);
        return Lake + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (Shore(angle) + .35f);
    }

    /// <summary>Depth of the lake's bowl at its middle.</summary>
    private const float LakeDepth = 2.5f;
    /// <summary>Deepest the sea floor gets.</summary>
    private const float SeaDepth = 6;
    /// <summary>Units out over which the sea floor drops one unit.</summary>
    internal const float SeaSlope = 8;

    /// <summary>How far the ground lies below the valley floor: a bowl under the lake, falling from its shore, so whoever wades
    /// its shallows stands a little down, and a floor under the sea, falling from where walking stops; zero everywhere else.</summary>
    public static float BedDepth(Vector2 p) => SandIsland.Bed(p, FloorDepth(p));

    /// <summary>The height of a terrain sample, including the mountain slopes and the beds under water.</summary>
    internal static float GroundHeight(Vector2 p) => Math.Max(0, MountainShape.Height(p) - .03f) * (1 - ValleyCaves.MouthWay(p)) - FloorDepth(p);

    /// <summary>The surface between the metre-spaced terrain samples.</summary>
    internal static float CliffHeight(Vector2 at) {
        var corner = at.Floor();
        var offset = at - corner;
        return Mathf.Lerp(Mathf.Lerp(GroundHeight(corner), GroundHeight(corner + Vector2.Right), offset.X),
            Mathf.Lerp(GroundHeight(corner + Vector2.Down), GroundHeight(corner + Vector2.One), offset.X), offset.Y);
    }

    // The lake and coast contain every change in walkable terrain height. Include a full stride past both shores.
    internal static bool LevelGroundAround(Vector2 p) => Along(p) < CoastLine - 12 && p.DistanceSquaredTo(Lake) > (LakeRadius + 2) * (LakeRadius + 2);

    internal static float FloorDepth(Vector2 p) {
        var offset = p - Lake;
        float reach = offset.Length() / Shore(MathF.Atan2(offset.Y, offset.X));
        // The bowl leaves the shore level and deepens gently, so the shallows reach well in.
        float lake = reach < 1 ? LakeDepth * (1 - reach * reach) * (1 - reach * reach) : 0;
        return Math.Max(lake, Math.Clamp(OutToSea(p) / SeaSlope, 0, SeaDepth));
    }

    public static bool WaterRing(Vector2 p) => p.DistanceTo(WaterPoint(p)) <= 1.6f;
    /// <summary>Metres in from the lake's shore that players, workers and wolves wade.</summary>
    public const float Wade = 2;
    /// <summary>Valley ground inside the map to walk on, the lake's shallows included, ignoring anything built or growing on it.</summary>
    public static bool Open(Vector2 p) =>
        p.X >= 1 && p.Y >= 1 && p.X <= Size - 2 && p.Y <= Size - 2 && FromMountains(p) > 0 && (!Sea(p) || SandIsland.Dry(p)) && !InLake(p, -Wade);
}
