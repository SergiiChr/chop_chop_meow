using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The walkable winter surface and the holes cut through it.</summary>
public sealed class LakeIce {
    internal const float Level = Terrain.LakeLevel + .065f;
    internal const float HoleRadius = .42f, Reach = 2.5f, PickReach = 1.4f;
    private const float StandDistance = .85f, StandReach = 1;
    internal const int TileLimit = Terrain.Size * Terrain.Size;
    private readonly World world;

    internal LakeIce(World world) {
        this.world = world;
        world.SeasonChanged += OnSeasonChanged;
    }

    public bool Frozen => world.Season == Season.Winter;
    internal HashSet<int>? OpenHoles => Frozen ? world.S.LakeIceHoles : null;

    /// <summary>Whether this exact spot is open water in a hole in the winter ice.</summary>
    public bool IsOpenHole(Vector2 at) {
        if (OpenHoles is not { } holes || !at.IsFinite()) return false;
        int site = SiteAt(at);
        return holes.Contains(site) && Covers(Center(site), at);
    }

    internal static int SiteAt(Vector2 at) => Terrain.TileIndex(Terrain.TileAt(at));
    internal static Vector2 Center(int site) => new(site % Terrain.Size, site / Terrain.Size);
    internal static int SiteOfOrder(int order) => (int)(Math.Abs((long)order) - 1);
    internal static bool ValidSite(int site) => (uint)site < TileLimit && Terrain.InLake(Center(site), -HoleRadius);
    internal static bool ValidSaved(HashSet<int>? holes) {
        if (holes == null) return true;
        foreach (int site in holes) if (!ValidSite(site)) return false;
        return true;
    }

    internal bool Open(int site) => OpenHoles?.Contains(site) == true;

    /// <summary>A position on the ice with room to work beside the hole.</summary>
    internal Vector2? Approach(int site, Vector2 from) {
        var center = Center(site);
        var side = center.DirectionTo(from);
        if (side == Vector2.Zero) side = Vector2.Down;
        for (int i = 0; i < 4; i++) {
            var stand = center + side.Rotated(i * Mathf.Pi / 2) * StandDistance;
            if (world.CanStand(stand)) return stand;
        }
        return null;
    }

    internal (Vector2 Hole, Vector2 Stand)? NearestAccess(Vector2 from) {
        if (OpenHoles is not { } holes) return null;
        (Vector2 Hole, Vector2 Stand)? best = null;
        float nearest = float.PositiveInfinity;
        foreach (int site in holes) {
            var center = Center(site);
            float distance = from.DistanceSquaredTo(center);
            if (distance >= nearest || Approach(site, from) is not Vector2 stand) continue;
            best = (center, stand);
            nearest = distance;
        }
        return best;
    }

    internal Vector2? HoleInReach(Vector2 from) =>
        NearestAccess(from) is { } use && from.DistanceSquaredTo(use.Hole) <= StandReach * StandReach ? use.Hole : null;

    internal string? BreakBlock(int site) {
        if (Open(site)) return "The ice hole is open.";
        if (world.BestTool(Mines.DiggingTool) == null) return "A pickaxe is required to break the ice.";
        var at = Center(site);
        foreach (var player in world.Players)
            if (player.CaveFloor == null && Covers(at, player.Pos)) return "Leave the ice hole clear.";
        foreach (var worker in world.Workers) if (Covers(at, worker.Pos)) return "Leave the ice hole clear.";
        foreach (var wolf in world.Wolves)
            if (wolf.CaveFloor == null && Covers(at, wolf.Pos)) return "Leave the ice hole clear.";
        return null;
    }

    private static bool Covers(Vector2 at, Vector2 feet) => at.DistanceSquaredTo(feet) < HoleRadius * HoleRadius;

    internal void Break(int site) {
        (world.S.LakeIceHoles ??= []).Add(site);
        world.Play("mine_ore", Center(site));
    }

    internal void Refreeze() {
        if (world.S.LakeIceHoles == null) return;
        world.S.LakeIceHoles = null;
        foreach (var player in world.Players) {
            if (player.LakeIceGatherOrder != 0) player.GatherClock = 0;
            if (player.FishingCast is { Water: FishingWater.Lake }) player.FishingCast = null;
            if (player.FishingCatch is { Water: FishingWater.Lake }) player.FishingCatch = null;
        }
    }

    private void OnSeasonChanged(Season season) {
        Refreeze();
        if (season != Season.Spring) return;
        // When the ice goes, give anyone over the deep water, and whatever they left there, a place on the bank.
        foreach (var player in world.Players) TakeToBank(player);
        foreach (var player in world.S.Absent.Values) TakeToBank(player);
        foreach (var worker in world.Workers) {
            if (!Terrain.InLake(worker.Pos, -Terrain.Wade)) continue;
            worker.Pos = Bank(worker.Pos);
            worker.SurfaceCrossing = default;
            worker.Route.Clear();
            worker.RouteRetry = 0;
        }
        foreach (var order in world.Orders) {
            if (!Terrain.InLake(order.Pos, -Terrain.Wade)) continue;
            order.Pos = Bank(order.Pos);
            order.Route.Clear();
            order.RouteRetry = 0;
        }
        foreach (var wolf in world.Wolves) {
            if (wolf.CaveFloor != null || !Terrain.InLake(wolf.Pos, -Terrain.Wade)) continue;
            wolf.Pos = Bank(wolf.Pos);
            wolf.Route.Clear();
            wolf.Jump = null;
        }
        // Nobody can wade out to these until the next winter.
        foreach (var thing in world.Things)
            if (thing.Kind is ThingKind.Grave or ThingKind.HumanCorpse or ThingKind.WolfCorpse or ThingKind.SpentCasing
                && thing.CaveFloor == null && Terrain.InLake(thing.Pos, -Terrain.Wade)) thing.Pos = Bank(thing.Pos);
    }

    private void TakeToBank(PlayerState player) {
        if (player.CaveFloor != null || !Terrain.InLake(player.Pos, -Terrain.Wade)) return;
        player.Pos = Bank(player.Pos);
        player.SurfaceCrossing = default;
        player.Warp++;
    }

    private Vector2 Bank(Vector2 from) {
        var direction = Terrain.Lake.DirectionTo(from);
        if (direction == Vector2.Zero) direction = Vector2.Down;
        for (int i = 0; i < 32; i++) {
            var bank = Terrain.WaterPoint(Terrain.Lake + direction.Rotated((i % 2 == 0 ? (i + 1) / 2 : -(i + 1) / 2) * Mathf.Tau / 32));
            if (world.CanStandDry(bank)) return bank;
        }
        return Terrain.Spawn;
    }
}
