using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Fish schools in the valley's lake and sea, and where players can cast into either body of water.</summary>
public sealed class FishSchools(World world) {
    private static readonly FishSchool[] schools = [
        new(FishingWater.Lake, NearBank(Terrain.Seaward, 4), 1.8f),
        new(FishingWater.Lake, NearBank(-Terrain.Sideways, 4.5f), 1.9f),
        new(FishingWater.Lake, NearBank(-Terrain.Seaward, 4), 1.7f),
        new(FishingWater.Sea, NearShore(-12, 5), 2),
        new(FishingWater.Sea, NearShore(6, 11), 2.4f),
        new(FishingWater.Sea, Terrain.Point(269, 11), 2.6f),
        new(FishingWater.Sea, Terrain.Point(277, -15), 2.4f),
    ];

    public static ReadOnlySpan<FishSchool> All => schools;

    private static Vector2 NearBank(Vector2 towardBank, float fromBank) =>
        Terrain.WaterPoint(Terrain.Lake + towardBank) - towardBank * fromBank;

    private static Vector2 NearShore(float across, float outToSea) =>
        Terrain.Point(Terrain.Waterline(across) + outToSea, across);

    /// <summary>The lake or sea surface at this point, clear of dry ground and walkable decking.</summary>
    public FishingWater? WaterAt(Vector2 at) {
        if (!at.IsFinite() || BadlandsTerrain.Contains(at) || world.WalkingSurfaces.HeightAt(at, out _) != null) return null;
        if (Terrain.InLake(at)) return FishingWater.Lake;
        if (!world.Beach.Covers(at)) return null;
        // A headland can rise through the coastal waterline.
        float across = Terrain.Across(at);
        if (Terrain.Along(at) < Terrain.Coast(across) + MountainShape.HeadlandLength &&
            MountainShape.Surface(at) > Beach.LevelAtTide(world.Beach.Tide) + Terrain.FloorDepth(at)) return null;
        return FishingWater.Sea;
    }

    /// <summary>The school containing this point in the given water, if any.</summary>
    public static FishSchool? SchoolAt(FishingWater water, Vector2 at) {
        foreach (var school in schools)
            if (school.Water == water && school.Center.DistanceSquaredTo(at) <= school.Radius * school.Radius) return school;
        return null;
    }

    /// <summary>
    /// What the acting player can cast at within their tackle's reach in metres.
    /// An unreachable target returns no result. Reachable water outside a school returns a target with no school.
    /// </summary>
    public FishingTarget? Target(Vector2 at, float reach) {
        var origin = world.Player;
        if (!float.IsFinite(reach) || reach <= 0 || origin.DistanceTo(at) > reach || world.Downed
            || world.Caves.Underground || world.Sheltered != 0 || world.S.Actor.SurfaceCrossing.Crossing != null
            || WaterAt(at) is not FishingWater water) return null;
        if (world.S.Actor.BoatId != 0) {
            if (water != FishingWater.Sea || world.S.Actor.BoatStep != BoatStep.None
                || world.Find(world.S.Actor.BoatId)?.Boat is not { LaunchLeft: <= 0 }) return null;
            return new(water, FishingAccess.Rowboat, SchoolAt(water, at));
        }
        if (world.Occupied || BadlandsTerrain.Contains(origin) || !world.CanStand(origin)) return null;

        FishingAccess access;
        if (world.Piers.Walkable(origin)) {
            if (water != FishingWater.Sea) return null;
            access = FishingAccess.Pier;
        } else if (water == FishingWater.Lake) {
            access = FishingAccess.LakeBank;
        } else {
            if (Terrain.InLake(origin)) return null;
            access = FishingAccess.SeaShore;
        }

        return new(water, access, SchoolAt(water, at));
    }
}
