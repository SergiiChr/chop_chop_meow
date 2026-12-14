using System;
using System.Linq;
using System.Numerics;
using Vector2 = Godot.Vector2;

namespace ChopChopMeow;

/// <summary>Deer pass between the mountains and the berry bushes, staying longer when fewer wolves patrol the valley.</summary>
public sealed class DeerHabitat(World world) {
    private const int VisitorsWithWolves = 2, BerriesPerBrowse = 3;
    private const float BrowseReach = 1.25f, Approach = .94f, ForageRadius = 24, BrowseSeconds = 2.8f;
    internal const float WalkPace = 1.35f;
    private const float ShortVisit = 62, LongVisit = 155, ArrivalGap = 7;
    private static readonly Route[] Routes = [new(188, -1, 20), new(172, -1, 14), new(147, 1), new(212, 1), new(46, -1)];
    private static readonly float[] LandingOffsets = [0, 3, -3, 7, -7];
    private static readonly float[] Turns = [0, .58f, -.58f, 1.16f, -1.16f];
    private static readonly Vector2[] Wander = [new(4, 8), new(9, -2), new(6, -12), new(-1, 6)];

    // A visitor that turns back into the mountains can return as the same deer.
    private readonly ValleyDeer[] members = Enumerable.Range(0, Routes.Length).Select(route => new ValleyDeer {
        Id = route + 1,
        Route = route,
        Antlers = route % 3 == 0,
    }).ToArray();
    private readonly DeerDefense defense = new(world);

    internal void Reset() {
        foreach (var deer in Herd) members[deer.Route] = deer;
    }

    private readonly record struct Route(Vector2 Refuge, Vector2 Valley) {
        public Route(float along, int side, float intoValley = 8) : this(
            Terrain.Point(along - 3, side * (Terrain.HalfWidth(along - 3, side) + 9)),
            Terrain.Point(along + 4, side * (Terrain.HalfWidth(along + 4, side) - intoValley))) { }
    }

    public ListView<ValleyDeer> Herd => new(world.S.ValleyDeer);
    public ListView<DeerHoofprints> Hoofprints => new(world.S.DeerHoofprints);
    public ValleyDeer? Find(int id) {
        foreach (var deer in Herd) if (deer.Id == id) return deer;
        return null;
    }

    internal string Inspect(ValleyDeer deer) {
        if (deer.Activity != DeerActivity.Downed) return defense.Inspect(deer);
        if (deer.MeatLeft == 0) return "No meat left on this deer.";
        if (world.WolfDeer.Guarding(deer)) return deer.DownedByWolf
            ? "A wolf brought down this deer. Wolves are guarding it." : "Wolves are guarding this deer.";
        return deer.DownedByWolf ? "A wolf brought down this deer. Meat remains." : "Downed deer. Meat remains.";
    }

    /// <summary>Takes the remaining raw meat within reach of an unguarded carcass, subject to backpack room.</summary>
    public void RecoverMeat(int id) {
        if (world.Busy() || world.Forwarded(Verb.RecoverDeerMeat, id)) return;
        if (Find(id) is not { Activity: DeerActivity.Downed } deer || world.Downed || world.Caves.Underground ||
            Doorways.Indoors(world.S.Actor) || world.S.Actor.BoatId != 0) return;
        if (deer.MeatLeft == 0) { world.Say("No meat left on this deer."); return; }
        if (world.WolfDeer.Guarding(deer)) { world.Say("Wolves are guarding this deer."); return; }
        if (world.Time < deer.Until || world.Player.DistanceSquaredTo(deer.Pos) > 1.75f * 1.75f ||
            !world.WolfJumps.SameLevel(world.Player, deer.Pos) || world.WolfSnap.ClearTo(world.Player, deer.Pos) != deer.Pos) {
            world.Say("Get closer to the downed deer.");
            return;
        }
        string item = World.ResourceItem(ThingKind.WolfCorpse);
        int taken = world.S.Backpack.Add(item, deer.MeatLeft);
        if (taken == 0) { world.Say("Backpack full. Store or sell some supplies."); return; }
        RemoveMeat(deer, taken);
        world.Got(item);
        world.Play("butcher_carcass", deer.Pos);
        world.Say("You recover raw meat from the deer.");
    }

    internal void RemoveMeat(ValleyDeer deer, float amount) {
        deer.MeatRemoved = Math.Min(ValleyDeer.CarcassMeat, deer.MeatRemoved + amount);
        if (deer.MeatLeft == 0) deer.MeatDepletedDay = world.Day;
    }

    /// <summary>Applies a combat hit to a living deer. A fatal hit leaves that same deer downed in the herd.</summary>
    internal void Strike(ValleyDeer deer, float damage, Vector2 from, bool byWolf = false) => defense.Strike(deer, damage, from, byWolf);

    internal static int RouteCount => Routes.Length;
    internal static bool ValidRoute(int route) => (uint)route < Routes.Length;
    internal static bool Valid(SaveState state, int day) =>
        state.ValleyDeer != null && state.DeerHoofprints != null && state.ValleyDeer.Count <= Routes.Length &&
        state.LastDeerFeedingNight >= 0 && state.LastDeerFeedingNight <= day &&
        float.IsFinite(state.NextDeerVisit) && state.NextDeerVisit >= 0 && ValidRoute(state.NextDeerRoute) &&
        state.ValleyDeer.All(d => d != null && d.Valid && d.Arrived <= state.Time && d.MeatDepletedDay <= day) &&
        state.ValleyDeer.Select(d => d.Route).Distinct().Count() == state.ValleyDeer.Count &&
        state.DeerHoofprints.All(h => h.Valid && h.BrowsedAt <= state.Time) &&
        state.DeerHoofprints.Select(h => h.Bush).Distinct().Count() == state.DeerHoofprints.Count;

    private int WolfCount() {
        int standing = ((1 << WolfPatrols.Dens.Length) - 1) & ~world.S.DensDestroyed;
        // In daylight and when the wolves head home, count the dens that will send wolves out again.
        if (!world.Dusk || world.WolfPatrols.WolvesRetreat) return BitOperations.PopCount((uint)standing) * world.Data.WolvesPerDen;
        return world.Wolves.Count + BitOperations.PopCount((uint)(standing & ~world.S.DensOut)) * world.Data.WolvesPerDen;
    }

    internal void Tick(float dt) {
        var state = world.S;
        float now = world.Time;
        int day = world.Day;
        for (int i = state.ValleyDeer.Count - 1; i >= 0; i--)
            if (state.ValleyDeer[i].MeatDepletedDay > 0 && state.ValleyDeer[i].MeatDepletedDay < day) state.ValleyDeer.RemoveAt(i);
        for (int i = state.DeerHoofprints.Count - 1; i >= 0; i--)
            if (state.DeerHoofprints[i].Expires(world.Data.DaySeconds) <= now) state.DeerHoofprints.RemoveAt(i);
        int wolves = WolfCount();
        int capacity = Math.Clamp(Routes.Length + VisitorsWithWolves - wolves, VisitorsWithWolves, Routes.Length);
        int visitors = 0;
        foreach (var deer in Herd) if (deer.Activity != DeerActivity.Downed) visitors++;
        if (visitors < capacity && state.ValleyDeer.Count < Routes.Length && now >= state.NextDeerVisit) {
            Arrive();
            state.NextDeerVisit = now + ArrivalGap;
            visitors++;
        }
        for (int i = state.ValleyDeer.Count - 1; i >= 0; i--) {
            var deer = state.ValleyDeer[i];
            var route = Routes[deer.Route];
            var previous = deer.Activity;
            if (previous == DeerActivity.Downed) continue;
            int place = --visitors;
            if (defense.Tick(deer, dt)) continue;
            if (previous == DeerActivity.Fleeing && deer.Activity == DeerActivity.Returning) deer.Goal = Landing(route);
            if (previous == DeerActivity.Watching) BeginForaging(deer);
            if (deer.Activity is DeerActivity.Foraging or DeerActivity.Browsing &&
                (place >= capacity || now >= deer.Arrived + (capacity == VisitorsWithWolves ? ShortVisit : LongVisit))) {
                deer.Activity = DeerActivity.Returning;
                deer.Goal = Landing(route);
                deer.Bush = 0;
            }
            switch (deer.Activity) {
                case DeerActivity.Entering:
                    if (WalkToLanding(deer, route, dt, mountain: true)) BeginForaging(deer);
                    break;
                case DeerActivity.Foraging:
                    Forage(deer, route, dt);
                    break;
                case DeerActivity.Browsing:
                    if (now < deer.Until) break;
                    if (world.Find(deer.Bush) is Thing bush) Browse(deer, bush);
                    BeginForaging(deer, pause: 1.2f);
                    break;
                case DeerActivity.Returning:
                    if (WalkToLanding(deer, route, dt, mountain: false)) deer.Activity = DeerActivity.Leaving;
                    break;
                case DeerActivity.Leaving:
                    if (Walk(deer, route.Refuge, dt, mountain: true)) state.ValleyDeer.RemoveAt(i);
                    break;
            }
        }
    }

    private void Arrive() {
        var state = world.S;
        for (int offset = 0; offset < Routes.Length; offset++) {
            int route = (state.NextDeerRoute + offset) % Routes.Length;
            bool occupied = false;
            foreach (var visitor in Herd) if (visitor.Route == route) { occupied = true; break; }
            if (occupied) continue;
            var (refuge, valley) = Routes[route];
            var deer = members[route];
            deer.Pos = refuge;
            deer.Heading = (valley - refuge).Angle();
            deer.Distance = 0;
            deer.Activity = DeerActivity.Entering;
            deer.Bush = 0;
            deer.Goal = Landing(Routes[route]);
            deer.Arrived = world.Time;
            deer.Until = 0;
            deer.Health = ValleyDeer.FullHealth;
            deer.DownedByWolf = false;
            deer.MeatRemoved = deer.MeatDepletedDay = 0;
            state.ValleyDeer.Add(deer);
            state.NextDeerRoute = (route + 1) % Routes.Length;
            return;
        }
    }

    private void BeginForaging(ValleyDeer deer, float pause = 0) {
        deer.Activity = DeerActivity.Foraging;
        deer.Goal = Vector2.Zero;
        deer.Bush = 0;
        deer.Until = world.Time + pause;
    }

    private void Forage(ValleyDeer deer, Route route, float dt) {
        if (world.Time < deer.Until) return;
        if (deer.Goal == Vector2.Zero) {
            var landing = Landing(route);
            FindBush(deer, landing);
            if (deer.Bush == 0) {
                int first = (deer.Id + (int)(world.Time / 9)) % Wander.Length;
                for (int i = 0; i < Wander.Length; i++) {
                    var offset = Wander[(i + first) % Wander.Length];
                    var spot = landing - MathF.Sign(Terrain.Across(landing)) * offset.X * Terrain.Sideways + offset.Y * Terrain.Seaward;
                    if (deer.Pos.DistanceSquaredTo(spot) < 4 || !Clear(deer.Pos, spot) || !Clear(spot, landing)) continue;
                    deer.Goal = spot;
                    break;
                }
                if (deer.Goal == Vector2.Zero) { BeginForaging(deer, pause: 3); return; }
            }
        }
        var before = deer.Pos;
        if (!Walk(deer, deer.Goal, dt, mountain: false)) {
            if (dt > 0 && deer.Pos == before) BeginForaging(deer, pause: 2);
            return;
        }
        if (world.Find(deer.Bush) is Thing bush && CanBrowse(deer, bush)) {
            deer.Heading = (bush.Pos - deer.Pos).Angle();
            deer.Activity = DeerActivity.Browsing;
            deer.Until = world.Time + BrowseSeconds;
        } else BeginForaging(deer, pause: 3);
    }

    private void FindBush(ValleyDeer deer, Vector2 valley) {
        float best = ForageRadius * ForageRadius;
        foreach (var bush in world.ThingsOf(ThingKind.Berries)) {
            float distance = deer.Pos.DistanceSquaredTo(bush.Pos);
            if (distance >= best || valley.DistanceSquaredTo(bush.Pos) >= ForageRadius * ForageRadius ||
                !HasBerries(bush) || RecentlyBrowsed(bush.Id)) continue;
            var fromBush = (deer.Pos - bush.Pos).Normalized();
            if (fromBush == Vector2.Zero) fromBush = Vector2.Right;
            foreach (float turn in Turns) {
                var spot = bush.Pos + fromBush.Rotated(turn) * Approach;
                if (!Clear(deer.Pos, spot) || !Clear(spot, valley)) continue;
                best = distance;
                deer.Goal = spot;
                deer.Bush = bush.Id;
                break;
            }
        }
    }

    private static bool HasBerries(Thing bush) => bush.Kind == ThingKind.Berries && bush.CaveFloor == null && bush.Remaining > 0;
    private bool RecentlyBrowsed(int bush) {
        foreach (var mark in Hoofprints)
            if (mark.Bush == bush) return world.Time - mark.BrowsedAt < 2 * world.Data.HourSeconds;
        return false;
    }
    private bool CanBrowse(ValleyDeer deer, Thing bush) =>
        deer.Activity != DeerActivity.Downed && HasBerries(bush) && deer.Pos.DistanceSquaredTo(bush.Pos) <= BrowseReach * BrowseReach && !RecentlyBrowsed(bush.Id);

    /// <summary>Takes berries from the bush the deer has reached, whether grown wild or planted, and leaves hoofprints there.</summary>
    internal bool Browse(ValleyDeer deer, Thing bush) {
        if (!CanBrowse(deer, bush) || Find(deer.Id) != deer || world.Find(bush.Id) != bush) return false;
        bush.Remaining -= Math.Min(BerriesPerBrowse, bush.Remaining);
        var mark = new DeerHoofprints(bush.Id, deer.X, deer.Y, deer.Heading, world.Time);
        var marks = world.S.DeerHoofprints;
        for (int i = 0; i < marks.Count; i++) {
            if (marks[i].Bush != bush.Id) continue;
            marks[i] = mark;
            return true;
        }
        marks.Add(mark);
        return true;
    }

    private Vector2 Landing(Route route) {
        foreach (float offset in LandingOffsets) {
            var spot = route.Valley + Terrain.Seaward * offset;
            if (Open(spot, mountain: false)) return spot;
        }
        return route.Valley;
    }

    private bool WalkToLanding(ValleyDeer deer, Route route, float dt, bool mountain) {
        var before = deer.Pos;
        if (Walk(deer, deer.Goal, dt, mountain)) return true;
        if (deer.Pos == before && dt > 0) deer.Goal = Landing(route);
        return false;
    }

    private bool Clear(Vector2 from, Vector2 to) {
        var delta = to - from;
        int steps = Math.Max(1, (int)MathF.Ceiling(delta.Length() * 2));
        for (int i = 1; i <= steps; i++)
            if (!Open(from + delta * (i / (float)steps), mountain: false)) return false;
        return true;
    }

    internal bool Open(Vector2 at, bool mountain) {
        if (Terrain.FromMountains(at) <= 0) return mountain;
        return World.Open(at) && !Terrain.InLake(at) && world.WaterDepth(at) <= 0 &&
            !world.Tunnel.RubbleBlocks(at) && world.CanStand(at);
    }

    internal bool Walk(ValleyDeer deer, Vector2 to, float dt, bool mountain, float pace = WalkPace) {
        var delta = to - deer.Pos;
        float left = delta.Length();
        if (left <= .0001f) return true;
        if (dt <= 0) return false;
        float step = Math.Min(left, dt * pace);
        var heading = delta / left;
        foreach (float turn in Turns) {
            var along = heading.Rotated(turn);
            var next = deer.Pos + along * step;
            if (!Open(next, mountain)) continue;
            deer.Pos = next;
            deer.Heading = along.Angle();
            deer.Distance += step;
            return turn == 0 && step == left;
        }
        return false;
    }
}
