using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The beach squares a shovel has stripped and the tide that puts their sand back.</summary>
public sealed class Beach(World world) {
    /// <summary>The item a shovel gathers from beach sand.</summary>
    public const string Sand = "sand";
    /// <summary>How much sand a shovel gathers from one square.</summary>
    public const int SandPerSquare = 10;
    /// <summary>How far high tide reaches past the inland edge of the sand so it covers whole squares.</summary>
    internal const float CrestMargin = 1.3f;
    /// <summary>How far inland of the coastline, in metres, no tide brings the sea up the valley.</summary>
    private const float BeyondTide = 22;
    private readonly List<int> flooded = [];
    private const float LowLevel = .018f, HighLevel = .5f;

    /// <summary>The sea surface's height as the tide rises.</summary>
    internal static float LevelAtTide(float tide) => Mathf.Lerp(LowLevel, HighLevel, tide);

    /// <summary>How far the tide has risen, from 0 at the new moon to 1 at the full moon.</summary>
    internal float Tide => HeldTide ?? world.Moonlight;
    /// <summary>A tide level that stays put while the moon moves on. Only checks set it, and it is not saved.</summary>
    internal float? HeldTide { get; set; }

    /// <summary>Days until the next tidal extreme, and whether it is high rather than low.</summary>
    public (float Days, bool High) NextTide {
        get {
            float phase = world.MoonPhaseAt(world.Time);
            bool high = phase >= .5f;
            return (((high ? 1 : .5f) - phase) * world.Data.MoonCycleDays, high);
        }
    }

    /// <summary>Distance the coast's waterline has moved inland at this point across the valley.</summary>
    private static float Shift(float across, float tide) =>
        Mathf.Lerp(Terrain.LowTideShift, HighTideShift(across), tide);

    /// <summary>How far inland high tide moves the coast from its original waterline at this point across the valley.</summary>
    internal static float HighTideShift(float across) => Terrain.SandWidth(across) + CrestMargin;

    /// <summary>Whether the full moon's tide can reach the middle or rim of a tree's base.</summary>
    internal static bool CoversTreeBaseAtHighTide(Vector2 center, float radius) {
        if (Terrain.Along(center) + radius < Terrain.CoastLine - BeyondTide) return false;
        if (Covered(center, 1)) return true;
        for (int side = 0; side < 8; side++)
            if (Covered(center + Vector2.FromAngle(side * (Mathf.Tau / 8)) * radius, 1)) return true;
        return false;
    }

    /// <summary>The tide share at which water reaches the sand below this point, or above 1 past the sand's edge.</summary>
    internal static float TideOverSand(Vector2 at, float across, float fromWaterline) =>
        fromWaterline < -Terrain.SandWidth(across) ? 1.25f
            : -Terrain.OutToSea(at) / (HighTideShift(across) - Terrain.LowTideShift);

    /// <summary>
    /// Metres of sea a walker at this point stands in at the current tide.
    /// The water deepens a metre every eight from its edge, over the flat sand the tide covers as over the sea floor.
    /// </summary>
    internal float Depth(Vector2 at) {
        if (Terrain.Along(at) < Terrain.CoastLine - BeyondTide) return 0;
        float tide = Tide, level = LevelAtTide(tide);
        if (SandIsland.NearShore(at)) return Math.Max(0, level - SandIsland.Height(at));
        float across = Terrain.Across(at);
        float inside = Terrain.Along(at) - Terrain.Waterline(across) + Shift(across, tide);
        return inside <= 0 ? 0 : Math.Min(level + Terrain.FloorDepth(at), inside / Terrain.SeaSlope);
    }

    /// <summary>Whether a point is sandy ground exposed at low tide on the mainland or island.</summary>
    internal static bool IsSand(Vector2 at) {
        if (SandIsland.Dry(at)) return true;
        float across = Terrain.Across(at);
        return Terrain.Along(at) > Terrain.Waterline(across) - Terrain.SandWidth(across)
            && !Terrain.Sea(at, across, Terrain.LowTideShift);
    }

    /// <summary>Whether the sea reaches this point at the current tide.</summary>
    internal bool Covers(Vector2 at) => Covered(at, Tide);

    /// <summary>Whether the sea covers this point at the given tide.</summary>
    internal static bool Covered(Vector2 at, float tide) {
        if (SandIsland.NearShore(at)) return SandIsland.Height(at) <= LevelAtTide(tide);
        float across = Terrain.Across(at);
        return Terrain.Sea(at, across, Shift(across, tide));
    }

    /// <summary>Whether a square's corners, side midpoints, and center are all wet or all dry as requested.</summary>
    private static bool SquareIs(Vector2 at, float tide, bool wet) {
        // The waterline can bow into a tile between its corners.
        for (float y = -.5f; y <= .5f; y += .5f)
            for (float x = -.5f; x <= .5f; x += .5f)
                if (Covered(at + new Vector2(x, y), tide) != wet) return false;
        return true;
    }

    /// <summary>Whether a shovel stripped this square and the tide has yet to refill it.</summary>
    public bool Stripped(Vector2I tile) => Terrain.OnMap(tile) && world.S.StrippedSand.Contains(Terrain.TileIndex(tile));
    /// <summary>The map indices of all stripped squares.</summary>
    internal HashSet<int> StrippedSquares => world.S.StrippedSand;

    /// <summary>Why the tide, stripped sand, or too little room in the backpack blocks a dig here.</summary>
    internal string? DigBlock(Vector2 at) {
        float tide = Tide;
        if (!IsSand(at)) return Covered(at, tide) ? "Choose dry, open ground." : null;
        if (!SquareIs(at, tide, wet: false)) return "Wait for the tide to uncover this sand.";
        if (Stripped(Terrain.TileAt(at))) return "No more sand left.";
        return world.Backpack.Room(Sand) < SandPerSquare ? "Make room for 10 sand in your backpack." : null;
    }

    /// <summary>Strips the square and gives its sand to the player who dug it.</summary>
    internal void Strip(Vector2 at) {
        world.S.StrippedSand.Add(Terrain.TileIndex(Terrain.TileAt(at)));
        world.S.Backpack.Add(Sand, SandPerSquare);
        world.Got(Sand);
        world.Diary.Roll(DiaryFind.Sand, at);
    }

    /// <summary>Refills stripped squares covered by the tide as the world clock advances.</summary>
    internal void Tick(float before) {
        var squares = world.S.StrippedSand;
        if (squares.Count == 0) return;
        // A sleep or a large tick can pass high tide without ending at it.
        float cycle = world.Data.DaySeconds * world.Data.MoonCycleDays;
        float tide = MathF.Floor(before / cycle) < MathF.Floor(world.Time / cycle) ? 1 : Tide;
        foreach (int index in squares)
            if (SquareIs(Position(index), tide, wet: true)) flooded.Add(index);
        foreach (int index in flooded) squares.Remove(index);
        flooded.Clear();
    }

    /// <summary>The center of the square at this map index.</summary>
    internal static Vector2 Position(int index) => new(index % Terrain.Size, index / Terrain.Size);

    /// <summary>Whether saved or received indices refer only to open beach squares.</summary>
    internal static bool Valid(HashSet<int>? squares) {
        if (squares == null) return false;
        foreach (int index in squares)
            if ((uint)index >= Terrain.Size * Terrain.Size || !IsSand(Position(index)) || !World.Open(Position(index))) return false;
        return true;
    }
}
