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

    internal int Revision { get; private set; }
    public bool Frozen => world.Season == Season.Winter;
    internal const float FreezeHours = 24, HoleFreezeHours = 1, ThickenHours = 24;
    internal float WinterHours => (world.DayInSeason - 1 + world.DayPhase) * 24;

    /// <summary>Hours since ice reached the spot, negative over water. Each freeze travels inward along a radius.</summary>
    private float Age(Vector2 at) {
        if (!Frozen || !Terrain.InLake(at)) return -1;
        float hours = WinterHours;
        int site = SiteAt(at);
        if (world.S.LakeIceHoles != null || world.S.RefreezingIce != null) {
            var center = Center(site);
            if (Covers(center, at)) {
                if (Open(site)) return -1;
                if (world.S.RefreezingIce?.TryGetValue(site, out int day) == true)
                    return hours - (day - 1) * 24 - HoleFreezeHours * (1 - at.DistanceTo(center) / HoleRadius);
            }
        }
        if (hours >= ThickenHours + FreezeHours) return ThickenHours;
        var offset = at - Terrain.Lake;
        return hours - FreezeHours * (1 - offset.Length() / Terrain.Shore(offset.Angle()));
    }

    internal bool Covered(Vector2 at) => Age(at) >= 0;

    internal bool Walkable(Vector2 at) => Covered(at) || !Terrain.InLake(at, -Terrain.Wade)
        && !IsOpenHole(at) && !(world.S.RefreezingIce?.ContainsKey(SiteAt(at)) == true && Covers(Center(SiteAt(at)), at));

    internal bool Thin(Vector2 at) => Age(at) is >= 0 and < ThickenHours && Terrain.InLake(at, -Terrain.Wade);

    internal bool CanBreak(int site) => ValidSite(site) && Covered(Center(site));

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
    internal static bool ValidSaved(SaveState state, int day) {
        if (state.LakeIceHoles == null && state.RefreezingIce == null && state.IceCracks == null) return true;
        if (SeasonCalendar.OnDay(day) != Season.Winter) return false;
        if (state.IceCracks is { } cracks)
            foreach (var (site, crack) in cracks)
                if (!ValidSite(site) || !(crack.Load is >= 0 and < IceCrack.Seconds) || !(crack.Since >= 0 && crack.Since <= state.Time)) return false;
        if (state.LakeIceHoles is { } holes)
            foreach (int site in holes) if (!ValidSite(site)) return false;
        if (state.RefreezingIce is { } patches)
            foreach (var (site, since) in patches)
                if (!ValidSite(site) || state.LakeIceHoles?.Contains(site) == true || since < 2 || since > SeasonCalendar.DayInSeason(day)) return false;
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
        if (!Covered(Center(site))) return "There is no ice here yet.";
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
        Revision++;
        world.S.IceCracks?.Remove(site);
        world.S.RefreezingIce?.Remove(site);
        (world.S.LakeIceHoles ??= []).Add(site);
        world.Play("mine_ore", Center(site));
    }

    internal void Refreeze() {
        Revision++;
        if (!Frozen) {
            world.S.IceCracks = null;
            world.S.RefreezingIce = null;
        }
        if (world.S.RefreezingIce is { } patches) {
            foreach (var (site, since) in patches)
                if ((world.DayInSeason - since) * 24 >= ThickenHours + HoleFreezeHours) patches.Remove(site);
            if (patches.Count == 0) world.S.RefreezingIce = null;
        }
        if (world.S.LakeIceHoles is not { } holes) return;
        if (Frozen) {
            var closing = world.S.RefreezingIce ??= [];
            foreach (int site in holes) closing[site] = world.DayInSeason;
        }
        world.S.LakeIceHoles = null;
        foreach (var player in world.Players) {
            if (player.LakeIceGatherOrder != 0) player.GatherClock = 0;
            if (player.FishingCast is { Water: FishingWater.Lake }) player.FishingCast = null;
            if (player.FishingCatch is { Water: FishingWater.Lake }) player.FishingCatch = null;
        }
    }

    /// <summary>One clock per patch, shared by everyone on it. Stepping away stops the clock until someone returns.</summary>
    internal void Tick(float before) {
        // Someone who broke through in winter's last seconds still goes under after the thaw.
        if (!Frozen && !(world.Season == Season.Spring && world.DayInSeason == 1 && world.DayPhase * world.Data.DaySeconds <= IceFall.Seconds)) return;
        foreach (var player in world.Players) {
            if (player.IceFall.HasValue) { Struggle(player); continue; }
            if (!OnThinIce(player)) continue;
            int site = SiteAt(player.Pos);
            var cracks = world.S.IceCracks ??= [];
            if (cracks.TryGetValue(site, out var crack) && crack.Since > 0) continue;
            Revision++;
            cracks[site] = crack with { Since = before };
        }
        foreach (var player in world.S.Absent.Values)
            if (player.IceFall.HasValue) Struggle(player);
        if (world.S.IceCracks is not { } active) return;
        foreach (var (site, crack) in active) {
            if (crack.Since == 0) {
                if (Age(Center(site)) >= ThickenHours) { active.Remove(site); Revision++; }
                continue;
            }
            float load = crack.Pressure(world.Time);
            bool occupied = false;
            foreach (var player in world.Players) {
                if (SiteAt(player.Pos) != site || !OnThinIce(player)) continue;
                occupied = true;
                if (load < IceCrack.Seconds) continue;
                using var acting = world.ActAs(player);
                var feet = player.Pos;
                world.StopForFall();
                world.WolfPatrols.SendHome(player.Id);
                player.IceFall = new(feet.X, feet.Y, world.Time);
                player.Pos = Center(site);
            }
            if (occupied && load >= IceCrack.Seconds) Break(site);
            else if (!occupied) {
                active[site] = new(Math.Min(crack.Pressure(before), IceCrack.Seconds - .01f), 0);
                Revision++;
            }
        }
        if (active.Count == 0) world.S.IceCracks = null;
    }

    private bool OnThinIce(PlayerState player) => player.CaveFloor == null && player.RespawnIn <= 0
        && player.BoatId == 0 && player.RescueCarrier == 0 && !player.Prone && Thin(player.Pos);

    private void Struggle(PlayerState player) {
        if (player.IceFall is { } fall && world.Time - fall.StartedAt >= IceFall.Seconds)
            world.Deaths.Drown(player);
    }

    /// <summary>Search outwards from the break and put the box one metre beyond the first safe footing.</summary>
    internal Vector2 RecoverySpot(Vector2 from) {
        const int directions = 96;
        for (int ring = 1; ring <= Terrain.LakeRadius * 20; ring++) {
            for (int i = 0; i < directions; i++) {
                var way = Vector2.FromAngle(i * Mathf.Tau / directions);
                var edge = from + way * (ring * .1f);
                if (!Safe(edge) || !Safe(edge + way * .5f) || !Safe(edge + way)) continue;
                return edge + way;
            }
        }
        return Bank(from);
    }

    private bool Safe(Vector2 at) => world.CanStand(at) && !Thin(at) && (!Terrain.InLake(at) || Covered(at));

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
        if (player.IceFall.HasValue || player.CaveFloor != null || !Terrain.InLake(player.Pos, -Terrain.Wade)) return;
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
