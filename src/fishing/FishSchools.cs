using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Fish schools in the valley's lake and sea, and where players can cast into either body of water.</summary>
public sealed class FishSchools(World world) {
    private const float ScareDistance = 1.5f;
    private const float PreferredSwim = 18, AwayLead = 4.5f, MinAwayAlignment = .36f;
    private static readonly FishSchool[] starting = [
        new(FishingWater.Lake, NearBank(Terrain.Seaward, 4), 1.8f),
        new(FishingWater.Lake, NearBank(-Terrain.Sideways, 4.5f), 1.9f),
        new(FishingWater.Lake, NearBank(-Terrain.Seaward, 4), 1.7f),
        new(FishingWater.Sea, NearShore(-12, 3.7f), 2),
        new(FishingWater.Sea, NearShore(6, 11), 2.4f),
        new(FishingWater.Sea, Terrain.Point(269, 11), 2.6f),
        new(FishingWater.Sea, Terrain.Point(277, -15), 2.4f),
    ];

    private readonly FishSchool[] settled = new FishSchool[starting.Length];

    internal static ReadOnlySpan<FishSchool> Starting => starting;

    /// <summary>The current fishing spots. Fish swimming to a new spot are unavailable until they regroup.</summary>
    public ReadOnlySpan<FishSchool> All {
        get {
            int count = 0;
            for (int i = 0; i < starting.Length; i++) {
                var relocation = RelocationAt(i);
                if (relocation is { } move && move.SwimmingAt(world.Time)) continue;
                settled[count++] = starting[i] with { Center = relocation?.To ?? starting[i].Center };
            }
            return settled.AsSpan(0, count);
        }
    }

    internal FishSchoolRelocation? RelocationAt(int index) =>
        world.S.FishSchoolRelocations.TryGetValue(index, out var relocation) ? relocation : null;

    private static Vector2 NearBank(Vector2 towardBank, float fromBank) =>
        Terrain.WaterPoint(Terrain.Lake + towardBank) - towardBank * fromBank;

    private static Vector2 NearShore(float across, float outToSea) =>
        Terrain.Point(Terrain.Waterline(across) + outToSea, across);

    internal void Tick() {
        foreach (var player in world.Players) {
            if (!CanWade(player)) continue;
            var position = player.Pos;
            if (Terrain.LevelGroundAround(position) || world.WaterDepth(position) <= 0 || WaterAt(position) is not FishingWater water) continue;
            for (int i = 0; i < starting.Length; i++) {
                if (starting[i].Water != water) continue;
                var relocation = RelocationAt(i);
                if (relocation is { } move && move.SwimmingAt(world.Time)) continue;
                var school = starting[i] with { Center = relocation?.To ?? starting[i].Center };
                float reach = school.Radius + ScareDistance;
                if (position.DistanceSquaredTo(school.Center) > reach * reach) continue;
                if (Escape(i, school, position) is FishSchoolRelocation escape) world.S.FishSchoolRelocations[i] = escape;
            }
        }
    }

    private static bool CanWade(PlayerState player) => player.BoatId == 0 && player.CaveFloor == null && player.Sheltered == 0 &&
        player.PierShed == 0 && player.SleepingAt == 0 && player.RespawnIn == 0 && !player.Mauled && player.Door == Doorway.None &&
        player.SurfaceCrossing.Crossing == null;

    private FishSchoolRelocation? Escape(int index, FishSchool school, Vector2 wader) {
        FishSchoolRelocation? best = null;
        float bestCost = float.PositiveInfinity;
        var away = wader.DirectionTo(school.Center);
        float minWaderGap = school.Radius + ScareDistance, diameter = 2 * school.Radius;
        const int sites = 16;
        for (int i = 0; i < sites; i++) {
            // Alternate between two rings at the lake and between near-shore and offshore water at sea.
            var candidate = school.Water == FishingWater.Lake
                ? NearBank(Vector2.FromAngle(i * (Mathf.Tau / sites)), i % 2 == 0 ? 4.5f : 6.5f)
                : NearShore(-35 + 5 * i, i % 2 == 0 ? 5 : 24);
            var offset = candidate - school.Center;
            float distance = offset.Length();
            if (distance <= diameter || wader.DistanceSquaredTo(candidate) <= minWaderGap * minWaderGap) continue;
            var towards = offset / distance;
            var heading = away == Vector2.Zero ? towards : away;
            float alignment = heading.Dot(towards);
            if (alignment < MinAwayAlignment) continue;
            float cost = MathF.Abs(distance - PreferredSwim) + 6 * (1 - alignment);
            if (cost >= bestCost ||
                !ClearOfSchools(index, school, candidate) || !ClearOfWaders(school, candidate) || !FitsWater(school, candidate)) continue;
            var bend = school.Center + heading * Math.Min(AwayLead, distance * .4f);
            var escape = new FishSchoolRelocation(school.Center, bend, candidate, world.Time);
            if (!CanSwim(school, escape)) continue;
            best = escape;
            bestCost = cost;
        }
        return best;
    }

    private bool CanSwim(FishSchool school, FishSchoolRelocation escape) {
        // Sample the curve and both sides of the swimming school before selecting the destination.
        int samples = Mathf.CeilToInt(escape.SwimLength);
        var before = escape.From;
        for (int i = 1; i <= samples; i++) {
            var at = escape.Along(i / (float)samples);
            var side = before.DirectionTo(at).Orthogonal() * school.Radius;
            if (SwimmableWaterAt(at) != school.Water || SwimmableWaterAt(at + side) != school.Water || SwimmableWaterAt(at - side) != school.Water) return false;
            before = at;
        }
        return true;
    }

    private bool ClearOfSchools(int index, FishSchool school, Vector2 candidate) {
        for (int i = 0; i < starting.Length; i++) {
            if (i == index || starting[i].Water != school.Water) continue;
            var center = RelocationAt(i)?.To ?? starting[i].Center;
            float gap = school.Radius + starting[i].Radius;
            if (center.DistanceSquaredTo(candidate) < gap * gap) return false;
        }
        return true;
    }

    private bool ClearOfWaders(FishSchool school, Vector2 candidate) {
        float reach = school.Radius + ScareDistance;
        foreach (var player in world.Players)
            if (player.Pos.DistanceSquaredTo(candidate) <= reach * reach && CanWade(player) &&
                world.WaterDepth(player.Pos) > 0 && WaterAt(player.Pos) == school.Water) return false;
        return true;
    }

    private bool FitsWater(FishSchool school, Vector2 center) {
        if (WaterAt(center) != school.Water) return false;
        for (int side = 0; side < 8; side++)
            if (WaterAt(center + Vector2.FromAngle(side * (Mathf.Tau / 8)) * school.Radius) != school.Water) return false;
        return true;
    }

    internal static bool ValidRelocations(Dictionary<int, FishSchoolRelocation>? relocations, float time) {
        if (relocations == null || relocations.Count > starting.Length) return false;
        foreach (var (index, move) in relocations) {
            if ((uint)index >= starting.Length || !float.IsFinite(move.StartedAt) || move.StartedAt < 0 || move.StartedAt > time) return false;
            var school = starting[index];
            if (!InWater(school.Water, move.From) || !InWater(school.Water, move.To) || move.From == move.To || !InWater(school.Water, move.Bend)) return false;
            var chord = move.To - move.From;
            float bendAlong = (move.Bend - move.From).Dot(chord);
            if (bendAlong <= 0 || bendAlong >= chord.LengthSquared()) return false;
        }
        return true;

        static bool InWater(FishingWater water, Vector2 at) => at.IsFinite() && (water == FishingWater.Lake ? Terrain.InLake(at)
            : Terrain.Sea(at) && MathF.Abs(Terrain.Across(at)) <= 45 && Terrain.Along(at) <= 290);
    }

    /// <summary>The lake or sea surface at this point, clear of dry ground and walkable decking.</summary>
    public FishingWater? WaterAt(Vector2 at) => SwimmableWaterAt(at) is { } water && world.WalkingSurfaces.HeightAt(at, out _) == null ? water : null;

    // A school can swim through the water under decking, even though a player cannot cast or wade there.
    private FishingWater? SwimmableWaterAt(Vector2 at) {
        if (!at.IsFinite() || BadlandsTerrain.Contains(at)) return null;
        if (Terrain.InLake(at)) return FishingWater.Lake;
        if (!world.Beach.Covers(at)) return null;
        // A headland can rise through the coastal waterline.
        float across = Terrain.Across(at);
        if (Terrain.Along(at) < Terrain.Coast(across) + MountainShape.HeadlandLength &&
            MountainShape.Surface(at) > Beach.LevelAtTide(world.Beach.Tide) + Terrain.FloorDepth(at)) return null;
        return FishingWater.Sea;
    }

    /// <summary>The school containing this point in the given water, if any.</summary>
    public FishSchool? SchoolAt(FishingWater water, Vector2 at) {
        foreach (var school in All)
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
        if (water == FishingWater.Lake && world.LakeIce.Frozen && !world.LakeIce.IsOpenHole(at)) return null;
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
            access = FishingAccess.LakeOnFoot;
        } else {
            if (Terrain.InLake(origin)) return null;
            access = FishingAccess.SeaShore;
        }

        return new(water, access, SchoolAt(water, at));
    }
}
