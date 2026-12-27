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
    private static readonly float NorthDepth = Badlands.Size.Y / 3;
    private static readonly Vector2 South = Badlands.Position + new Vector2(0, NorthDepth);
    private static readonly float SouthWidth = Badlands.Size.X / 2, SouthDepth = Badlands.End.Y - South.Y;
    private static readonly LandClaim Southwest = new(1, "Southwest Badlands", new Rect2(South, new Vector2(SouthWidth, SouthDepth)), BadlandsPrice);
    private static readonly LandClaim Southeast = new(2, "Southeast Badlands", new Rect2(South + new Vector2(SouthWidth, 0), new Vector2(SouthWidth, SouthDepth)), BadlandsPrice);
    private static readonly LandClaim North = new(3, "North Badlands", new Rect2(Badlands.Position, new Vector2(Badlands.Size.X, NorthDepth)), BadlandsPrice);
    private static readonly LandClaim[] claims = [Starting, Southwest, Southeast, North];
    public static ReadOnlySpan<LandClaim> All => claims;

    /// <summary>The claim containing a point on the surface, or null outside the regions covered by the map.</summary>
    public static LandClaim? At(Vector2 point) {
        if (Starting.Bounds.HasPoint(point)) return Starting;
        if (!BadlandsTerrain.Contains(point)) return null;
        if (point.Y < South.Y) return North;
        return point.X < Southeast.Bounds.Position.X ? Southwest : Southeast;
    }

    /// <summary>Whether the settlement owns this claim.</summary>
    public bool Owns(LandClaim claim) => claim.Id == Starting.Id || (Purchased & (1 << claim.Id)) != 0;

    internal int Purchased => world.S.PurchasedLandClaims;

    internal static bool ValidPurchases(int purchased) {
        foreach (var claim in All) if (claim.Price > 0) purchased &= ~(1 << claim.Id);
        return purchased == 0;
    }

    /// <summary>Buys the claim under an explored map point for the whole settlement, using the bank before the buyer's backpack.</summary>
    public bool Buy(int id, Vector2 point) {
        if (!MapRevealed || !point.IsFinite() || At(point) is not LandClaim claim || claim.Id != id
            || Owns(claim) || !world.Explored(point.Round())) return false;
        if (world.Busy() || world.Forwarded(Verb.BuyLandClaim, claim.Id, at: point)) return false;
        if (!world.PayFromBankAndBackpack(claim.Price)) { world.Say("Not enough coins in the bank and your backpack."); return false; }

        world.S.PurchasedLandClaims |= 1 << claim.Id;
        world.Play("buy_coins", world.Player);
        world.Say($"{claim.Name} is now your land.");
        return true;
    }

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
