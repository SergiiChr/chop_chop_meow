using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Saltpeter, the pale mineral that crusts the walls of the cave's passages.</summary>
public static class Saltpeter {
    public const string Item = "saltpeter";
    /// <summary>The milestone a world reaches when a player first sees a deposit.</summary>
    internal const string Seen = "saw_saltpeter";
    /// <summary>The least and the most saltpeter a deposit starts with.</summary>
    public const int Least = 10, Most = 200;
    /// <summary>How many bats above the valley minimum produce one more deposit that night.</summary>
    private const int BatsPerExtraDeposit = 8;
    /// <summary>Metres of passage between one deposit and the next, about, and how far from a passage's ends they keep.</summary>
    private const float Apart = 24, FromEnds = 5;
    /// <summary>Metres over the floor at which a deposit's place on the wall is found, and how far from the passage's middle the wall is looked for.</summary>
    internal const float Knee = .5f;
    private const float WallReach = 2.5f;
    /// <summary>Metres out from a deposit's wall at which whoever mines it has to find floor to stand on.</summary>
    internal const float StandOff = .45f;

    private const float NewSiteSpacing = 4, SiteClearance = 2, PlayerClearance = 3;
    private readonly record struct Site(Vector2 Pos, float Floor, float Rotation, int Amount) {
        internal Vector2 Front => Pos - Vector2.FromAngle(Rotation) * StandOff;

        internal bool Near(Vector2 point, float floor, float distance) =>
            Math.Abs(Floor - floor) < CaveMap.StepHeight && Pos.DistanceSquaredTo(point) < distance * distance;
    }

    private static readonly Lazy<Site[]> initialSites = new(InitialSites);
    private static readonly Lazy<Site[]> renewalSites = new(RenewalSites);

    /// <summary>
    /// How large a deposit is drawn for what is left in it, against the largest: its bulk follows the amount, so the
    /// smallest is about half as wide as the largest.
    /// </summary>
    public static float Size(int remaining) => .3f + .95f * MathF.Cbrt(Math.Clamp(remaining / (float)Most, 0, 1));

    /// <summary>Notes the first time the acting player, underground, has a deposit in sight.</summary>
    internal static void Look(World world) {
        if (world.Reached(Seen)) return;
        foreach (var deposit in world.ThingsOf(ThingKind.Saltpeter))
            if (world.Caves.Sees(deposit)) { world.S.Milestones.Add(Seen); return; }
    }

    /// <summary>
    /// Sets the deposits of a new world into the walls of the passages where a player can walk or bend, each where there
    /// is floor to stand on in front of it.
    /// Each holds its own amount and faces out of its wall (<see cref="Thing.Rotation"/> points into the rock).
    /// </summary>
    internal static void Furnish(World world) {
        foreach (var site in initialSites.Value) Place(world, site);
        int sites = renewalSites.Value.Length;
        if (sites > 0) world.S.NextSaltpeterSite = Random.Shared.Next(sites) + 1;
    }

    private static Site[] InitialSites() {
        var sites = new List<Site>();
        var random = new Random(4127);
        foreach (var tunnel in ValleyCaves.Map.Tunnels) {
            if (tunnel.Room || tunnel.Stance == CaveStance.Crawling || tunnel.Length < 2 * FromEnds + 2) continue;
            for (float metres = FromEnds + Next() * Apart * .5f; metres < tunnel.Length - FromEnds; metres += Apart * (.7f + .6f * Next())) {
                int amount = Least + (int)MathF.Round((Most - Least) * Next() * Next());
                var middle = tunnel.At(metres);
                var aside = ValleyCaves.Ground(tunnel.At(metres + .5f) - middle).Normalized().Orthogonal() * (Next() < .5f ? -1 : 1);
                if (!InWall(middle, aside, out var at) && !InWall(middle, aside = -aside, out at)) continue;
                sites.Add(new Site(at, middle.Y, aside.Angle(), amount));
            }
        }
        return sites.ToArray();

        float Next() => (float)random.NextDouble();
    }

    /// <summary>Finds and shuffles fresh wall sites, kept away from the starting deposits and one another.</summary>
    private static Site[] RenewalSites() {
        var sites = new List<Site>();
        var random = new Random(7439);
        foreach (var tunnel in ValleyCaves.Map.Tunnels) {
            if (tunnel.Room || tunnel.Stance == CaveStance.Crawling) continue;
            for (float metres = FromEnds + (float)random.NextDouble() * NewSiteSpacing;
                metres < tunnel.Length - FromEnds; metres += NewSiteSpacing) {
                var middle = tunnel.At(metres);
                var side = ValleyCaves.Ground(tunnel.At(metres + .5f) - middle).Normalized().Orthogonal();
                Consider(middle, side);
                Consider(middle, -side);
            }
        }
        var ordered = sites.ToArray();
        random.Shuffle(ordered);
        return ordered;

        void Consider(Vector3 middle, Vector2 side) {
            if (!InWall(middle, side, out var at)) return;
            float floor = middle.Y;
            int amount = Least + (int)MathF.Round((Most - Least) * (float)random.NextDouble() * (float)random.NextDouble());
            var site = new Site(at, floor, side.Angle(), amount);
            if (!Caves.Lies(ThingKind.Saltpeter, at, floor)
                || !ValleyCaves.Map.Stand(site.Front, floor, out var spot) || spot.Stance == CaveStance.Crawling) return;
            if (NearStory(site, ValleyCaves.Diary) || NearStory(site, ValleyCaves.Campfire)
                || NearStory(site, CaveBlockage.At)) return;
            foreach (var deadEnd in ValleyCaves.DeadEnds)
                if (NearStory(site, deadEnd)) return;
            foreach (var initial in initialSites.Value)
                if (initial.Near(at, floor, SiteClearance)) return;
            foreach (var other in sites)
                if (other.Near(at, floor, SiteClearance)) return;
            sites.Add(site);
        }
    }

    private static bool NearStory(Site site, Vector3 story) =>
        site.Near(ValleyCaves.Ground(story), story.Y, SiteClearance + 1);

    /// <summary>At dawn the server clears depleted deposits and adds what the valley colony produced at unused wall sites.</summary>
    internal static void AtDawn(World world, int population) {
        if (world.Remote || world.S.NextSaltpeterSite == 0) return;
        var sites = renewalSites.Value;
        var used = world.S.UsedSaltpeterSites ??= SitesWithDeposits(world, sites);
        world.S.Things.RemoveAll(ThingKind.Saltpeter, static deposit => deposit.Remaining <= 0);
        if (used.Count == sites.Length) return;
        var habitat = BatHabitats.Regions[BatHabitats.Valley];
        int extraBats = population - habitat.Minimum;
        int left = 1 + extraBats / BatsPerExtraDeposit;
        for (int checkedSites = 0; checkedSites < sites.Length && left > 0; checkedSites++) {
            int number = world.S.NextSaltpeterSite;
            world.S.NextSaltpeterSite = number % sites.Length + 1;
            var site = sites[number - 1];
            if (used.Contains(number) || !Clear(world, site)) continue;
            int amount = Least + (site.Amount - Least) * extraBats / (habitat.Maximum - habitat.Minimum);
            Place(world, site with { Amount = amount });
            used.Add(number);
            left--;
        }
    }

    /// <summary>Existing deposits reveal the used renewal sites when a save carries no site history.</summary>
    private static HashSet<int> SitesWithDeposits(World world, Site[] sites) {
        var used = new HashSet<int>();
        foreach (var deposit in world.ThingsOf(ThingKind.Saltpeter))
            for (int index = 0; index < sites.Length; index++)
                if (sites[index].Pos == deposit.Pos && sites[index].Floor == deposit.CaveFloor) used.Add(index + 1);
        return used;
    }

    private static bool Clear(World world, Site site) {
        foreach (var player in world.Players)
            if (player.CaveFloor is float floor && site.Near(player.Pos, floor, PlayerClearance)) return false;
        foreach (var thing in world.Things)
            if (thing.CaveFloor is float floor && site.Near(thing.Pos, floor, SiteClearance)) return false;
        return true;
    }

    private static void Place(World world, Site site) =>
        world.Add(ThingKind.Saltpeter, site.Pos, site.Amount, site.Rotation).CaveFloor = site.Floor;

    internal static bool Valid(SaveState save) {
        if (save.NextSaltpeterSite == 0) return save.UsedSaltpeterSites == null;
        uint length = (uint)renewalSites.Value.Length;
        if ((uint)(save.NextSaltpeterSite - 1) >= length) return false;
        if (save.UsedSaltpeterSites is { } used)
            foreach (int number in used)
                if ((uint)(number - 1) >= length) return false;
        return true;
    }

    /// <summary>The point of the wall to one side of a passage's middle that has floor to stand on in front of it.</summary>
    private static bool InWall(Vector3 middle, Vector2 aside, out Vector2 at) =>
        ValleyCaves.Wall(middle, aside, Knee, WallReach, out at) && ValleyCaves.Map.Stand(at - aside * StandOff, middle.Y, out _);
}
