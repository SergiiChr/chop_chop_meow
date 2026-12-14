using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The settlement's surface claims, in the same world coordinates used for building and exploration.</summary>
public sealed class LandClaims(World world) {
    private const int BadlandsPrice = 5000;
    internal const string BadlandsBuildAttempt = "badlands_build_attempt", PrivateProperty = "private_property";
    internal const string OutsideOwnedLand = "The whole building must stand on your land.";

    public static readonly LandClaim Starting = new(0, "Valley", new Rect2(-.5f, -.5f, Terrain.Size, Terrain.Size), 0);
    private static readonly Rect2 Badlands = BadlandsTerrain.Footprint;
    private static readonly LandClaim[] claims = Layout();
    public static ReadOnlySpan<LandClaim> All => claims;

    private static LandClaim[] Layout() {
        float northDepth = Badlands.Size.Y / 3;
        var south = Badlands.Position + new Vector2(0, northDepth);
        float half = Badlands.Size.X / 2, southDepth = Badlands.End.Y - south.Y;
        return [
            Starting,
            new(1, "Southwest Badlands", new Rect2(south, new Vector2(half, southDepth)), BadlandsPrice),
            new(2, "Southeast Badlands", new Rect2(south + new Vector2(half, 0), new Vector2(half, southDepth)), BadlandsPrice),
            new(3, "North Badlands", new Rect2(Badlands.Position, new Vector2(Badlands.Size.X, northDepth)), BadlandsPrice),
        ];
    }

    /// <summary>The claim containing a point on the surface, or null outside the regions covered by the map.</summary>
    public static LandClaim? At(Vector2 point) {
        foreach (var claim in claims) if (claim.Bounds.HasPoint(point)) return claim;
        return null;
    }

    /// <summary>Whether the settlement owns this claim.</summary>
    public bool Owns(LandClaim claim) => claim.Id == Starting.Id;

    /// <summary>Whether the map has been revealed by a build attempt in the Badlands.</summary>
    public bool MapRevealed => world.Reached(BadlandsBuildAttempt);

    /// <summary>Whether all ground under the given footprint belongs to the settlement.</summary>
    public bool OwnsFootprint(Rect2 footprint) {
        if (Starting.Bounds.Encloses(footprint)) return Owns(Starting);
        if (!Badlands.Encloses(footprint)) return false;
        foreach (var claim in claims) if (claim.Bounds.Intersects(footprint) && !Owns(claim)) return false;
        return true;
    }
}
