using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The ferries between the valley and Town, and everyone's trips on them.
/// Each finished Pier has a ferry of its own, which lands at the end of its finger.
/// With no Pier a single ferry stops short of the open shore nearest the oldest trading post.
/// A ferry waits out of view until someone needs it, and at its landing until everyone on their way to it is aboard.
/// </summary>
public sealed class Ferries(World world) {
    /// <summary>The id of the ferry that lands off the open shore.</summary>
    public const int Shore = -1;
    /// <summary>Metres a second a ferry sails in open water.</summary>
    public const float Cruise = 3.4f;
    /// <summary>
    /// How a ferry's speed falls off near its landing: <paramref name="Creep"/> metres a second at the landing, and
    /// <paramref name="Gain"/> more for every metre out, up to <see cref="Cruise"/>.
    /// </summary>
    private readonly record struct Approach(float Creep, float Gain) {
        internal float Speed(float outward) => Math.Min(Cruise, Creep + Gain * outward);
        /// <summary>Seconds to sail between the landing and a point <paramref name="outward"/> metres out.</summary>
        internal float Seconds(float outward) {
            float slowsFrom = (Cruise - Creep) / Gain;
            return outward <= slowsFrom ? MathF.Log((Creep + Gain * outward) / Creep) / Gain
                : MathF.Log(Cruise / Creep) / Gain + (outward - slowsFrom) / Cruise;
        }
    }
    // A ferry creeps in over the shallows of the open shore and backs off them, and comes straight up to a Pier and away from it.
    private static readonly Approach ShoreIn = new(.35f, .22f), ShoreOut = new(.35f, .5f), PierIn = new(.8f, 1), PierOut = new(.8f, 1.2f);
    private static Approach In(FerryState ferry) => ferry.Id == Shore ? ShoreIn : PierIn;
    private static Approach Out(FerryState ferry) => ferry.Id == Shore ? ShoreOut : PierOut;
    /// <summary>Seconds the ramp takes to come down after landing, and to go up before casting off.</summary>
    public const float RampSeconds = 1;
    /// <summary>
    /// Seconds between one traveller and the next starting on or off: one by one into the water, or, across a Pier,
    /// between one pair of workers side by side and the next.
    /// </summary>
    private const float ShoreGap = 1.3f, PierGap = .45f;
    /// <summary>Seconds a ferry bringing someone back from Town stays out of view.</summary>
    public const float TownSeconds = 5;
    /// <summary>Metres out a ferry enters its lane at the nearest, and the step it tries further out while a player would see it appear.</summary>
    private const float NearestStart = 14, StartStep = 2;
    /// <summary>Seconds after a ferry enters its lane within which someone in Town still counts as aboard it.</summary>
    private const float JoinSeconds = .5f;
    /// <summary>Seconds a hop between the ramp's tip and the water takes.</summary>
    internal const float HopSeconds = .45f;
    /// <summary>Seconds a landed ferry with nobody left to wait for stays before casting off.</summary>
    private const float Linger = .6f;
    /// <summary>Metres from a landing's gate within which a traveller is at it.</summary>
    internal const float GateReach = 1.6f;
    /// <summary>Metres along the shore, either way from straight below the trading post, searched for a clear place to land.</summary>
    private const int ShoreSearch = 40;
    private const float SubStep = .1f;

    private readonly Dictionary<int, FerryLane> lanes = new();

    private List<FerryState> All => world.S.Ferries;
    /// <summary>Every ferry, for the view and for checks.</summary>
    public ListView<FerryState> Fleet => new(world.S.Ferries);

    public FerryState? Find(int id) {
        if (id == 0) return null;
        foreach (var ferry in All) if (ferry.Id == id) return ferry;
        return null;
    }

    // ---------- Landings and lanes ----------

    internal static FerryLanding LandingOf(FerryState ferry) => ferry.Id == Shore
        ? FerryLanding.OffShore(ferry.Anchor, ferry.Rotation) : FerryLanding.AtFinger(ferry.Id, ferry.Anchor, ferry.Rotation);

    private FerryLane LaneOf(FerryState ferry, in FerryLanding landing) {
        if (!lanes.TryGetValue(ferry.Id, out var lane) || lane.Dock != landing.Dock || lane.Seaward != landing.Seaward)
            lanes[ferry.Id] = lane = new FerryLane(landing.Dock, landing.Seaward);
        return lane;
    }

    /// <summary>Where a ferry's middle lies, and the way its bow points.</summary>
    public (Vector2 At, Vector2 Bow) PoseOf(FerryState ferry) => PoseAt(ferry, ferry.Out);

    /// <summary>Where a ferry's middle would lie <paramref name="outward"/> metres out along its lane, and the way its bow would point.</summary>
    internal (Vector2 At, Vector2 Bow) PoseAt(FerryState ferry, float outward) => LaneOf(ferry, LandingOf(ferry)).Pose(outward);

    /// <summary>How far along a landed ferry's ramp is to being down: none while it sails, all once it has been lowered, and back up as it casts off.</summary>
    public static float RampDown(FerryState ferry) => ferry.Leg switch {
        FerryLeg.Landed => Math.Clamp(ferry.Timer / RampSeconds, 0, 1),
        FerryLeg.Outbound => 1 - Math.Clamp(ferry.Timer / RampSeconds, 0, 1),
        _ => 0
    };

    /// <summary>Whether a ferry takes new travellers: the one off the open shore only finishes its trip once a Pier is open.</summary>
    private bool Serves(FerryState ferry) => ferry.Id != Shore || !AnyPier();

    private bool AnyPier() {
        foreach (var pier in world.ThingsOf(ThingKind.Pier)) if (pier.PierStage == PierStage.Open) return true;
        return false;
    }

    /// <summary>
    /// Moves the open shore's landing to the clear stretch of the low-tide edge nearest the oldest trading post,
    /// or nearest the starting clearing while there is no post.
    /// </summary>
    private void Fix(FerryState ferry) {
        if (ferry.Id != Shore) return;
        Thing? post = null;
        foreach (var sign in world.ThingsOf(ThingKind.Signpost)) if (post == null || sign.Id < post.Id) post = sign;
        var anchor = post?.Pos ?? Terrain.Spawn;
        float middle = MathF.Round(Terrain.Across(anchor)), nearest = float.PositiveInfinity;
        for (int aside = -ShoreSearch; aside <= ShoreSearch; aside++) {
            var edge = PierSite.Snap(Terrain.Point(Terrain.CoastLine, middle + aside));
            float rotation = PierSite.RotationAt(edge), distance = edge.DistanceSquaredTo(anchor);
            var landing = FerryLanding.OffShore(edge, rotation);
            if (distance >= nearest || !world.CanStand(landing.Gate) || Terrain.FromMountains(landing.Dock) < 3) continue;
            nearest = distance; ferry.Anchor = edge; ferry.Rotation = rotation;
        }
    }

    // ---------- The fleet ----------

    /// <summary>Gives every finished Pier its ferry and the open shore one while there is no Pier, and takes away a ferry whose landing is gone.</summary>
    private void Muster() {
        bool piers = false;
        foreach (var pier in world.ThingsOf(ThingKind.Pier)) {
            if (pier.PierStage != PierStage.Open) continue;
            piers = true;
            if (Find(pier.Id) == null) All.Add(new FerryState { Id = pier.Id, Anchor = pier.Pos, Rotation = pier.Rotation });
        }
        for (int i = All.Count - 1; i >= 0; i--) {
            var ferry = All[i];
            bool gone = ferry.Id == Shore ? piers && ferry.Leg == FerryLeg.Away && !Used(ferry)
                : world.Find(ferry.Id) is not { Kind: ThingKind.Pier, PierStage: PierStage.Open };
            if (!gone) continue;
            Strand(ferry);
            All.RemoveAt(i); lanes.Remove(ferry.Id);
        }
        if (piers || Find(Shore) != null) return;
        var shore = new FerryState { Id = Shore };
        Fix(shore);
        All.Add(shore);
    }

    private bool Used(FerryState ferry) {
        foreach (var w in world.S.Workers) if (w.Ferry == ferry.Id) return true;
        foreach (var o in world.S.Orders) if (o.Ferry == ferry.Id) return true;
        return false;
    }

    /// <summary>
    /// A ferry is gone with its landing: whoever was on the way to it over ground they can walk starts over, and
    /// whoever was aboard or between it and the landing is back in Town, to come on another ferry.
    /// </summary>
    private void Strand(FerryState ferry) {
        foreach (var w in world.S.Workers) Strand(w, ferry);
        foreach (var o in world.S.Orders) Strand(o, ferry);
    }

    private void Strand(ITraveller t, FerryState ferry) {
        if (t.Ferry != ferry.Id) return;
        bool ashore = t.Passage == Passage.ToLanding && world.CanStand(t.Pos);
        t.Ferry = 0; t.PassageStep = 0; t.Route.Clear();
        t.Passage = ashore ? Passage.None : Passage.Town;
    }

    // ---------- A ferry's round ----------

    /// <summary>Who a ferry has to do with: how many are getting off it, getting on, on the way to it, and staying aboard.</summary>
    private struct Load {
        /// <summary>Aboard at the landing and due to get off.</summary>
        public int Off;
        /// <summary>On the way off the ferry, and on the way onto it.</summary>
        public int GettingOff, Boarding;
        /// <summary>Workers and carts on the way to the landing, with a way there.</summary>
        public int Coming, CartsComing;
        /// <summary>Aboard and staying aboard, and the carts among everyone aboard or boarding.</summary>
        public int Staying, Carts;
    }

    private Load LoadOf(FerryState ferry, bool night) {
        var load = new Load();
        foreach (var w in world.S.Workers) Note(ref load, w, ferry, night, false);
        foreach (var o in world.S.Orders) Note(ref load, o, ferry, night, true);
        return load;
    }

    private static void Note(ref Load load, ITraveller t, FerryState ferry, bool night, bool cart) {
        if (t.Ferry != ferry.Id) return;
        switch (t.Passage) {
            case Passage.Aboard:
                if (ferry.Leg == FerryLeg.Landed && !t.TownBound(night)) load.Off++; else load.Staying++;
                if (cart) load.Carts++;
                break;
            case Passage.Boarding: load.Boarding++; if (cart) load.Carts++; break;
            case Passage.GettingOff: load.GettingOff++; break;
            case Passage.ToLanding when !t.Stuck && t.TownBound(night): if (cart) load.CartsComing++; else load.Coming++; break;
        }
    }

    internal void Tick(float dt) {
        Muster();
        bool night = world.Dusk;
        foreach (var ferry in All) {
            var load = LoadOf(ferry, night);
            // A cart comes aboard only while one of the cart places is free, so a third cart is nobody to wait for.
            int coming = load.Coming + Math.Min(load.CartsComing, FerryPlan.CartSpots.Length - load.Carts);
            switch (ferry.Leg) {
                case FerryLeg.Away:
                    if (ferry.Timer > 0) {
                        ferry.Timer = Math.Max(0, ferry.Timer - dt);
                        if (ferry.Timer == 0) SailIn(ferry);
                    } else if (coming > 0 || load.Staying > 0) SailIn(ferry);
                    break;
                case FerryLeg.Inbound:
                    ferry.Timer += dt;
                    Sail(ferry, dt, -1);
                    if (ferry.Out <= 0) { ferry.Leg = FerryLeg.Landed; ferry.Out = 0; ferry.Timer = 0; ferry.NextMove = RampSeconds; }
                    break;
                case FerryLeg.Landed:
                    ferry.Timer += dt;
                    float gap = ferry.Id == Shore ? ShoreGap : PierGap;
                    while (ferry.Timer >= ferry.NextMove && Release(ferry, ref load, night)) {
                        // At a Pier a second worker starts beside the first.
                        for (int beside = 1; beside < (ferry.Id == Shore ? 1 : FerryPlan.Abreast); beside++) Release(ferry, ref load, night);
                        ferry.NextMove = Math.Max(ferry.NextMove, ferry.Timer - dt) + gap;
                    }
                    if (load.Off == 0 && load.GettingOff == 0 && load.Boarding == 0 && coming == 0 && ferry.Timer >= ferry.NextMove + Linger) {
                        ferry.Leg = FerryLeg.Outbound; ferry.Timer = 0;
                    }
                    break;
                case FerryLeg.Outbound:
                    ferry.Timer += dt;
                    if (ferry.Timer < RampSeconds) break;
                    Sail(ferry, dt, 1);
                    var lane = LaneOf(ferry, LandingOf(ferry));
                    if (ferry.Out >= lane.End || ferry.Out >= NearestStart && Hidden(lane.Pose(ferry.Out).At)) ReachTown(ferry, night);
                    break;
            }
        }
    }

    /// <summary>Brings a ferry waiting out of view into its lane, as far out as no player sees it appear.</summary>
    private void SailIn(FerryState ferry) {
        Fix(ferry);
        var lane = LaneOf(ferry, LandingOf(ferry));
        float start = NearestStart;
        while (start < lane.End && !Hidden(lane.Pose(start).At)) start += StartStep;
        ferry.Out = Math.Min(start, lane.End); ferry.Leg = FerryLeg.Inbound; ferry.Timer = 0;
    }

    /// <summary>Whether no player in the valley can see a ferry whose middle is at a spot.</summary>
    private bool Hidden(Vector2 at) {
        float sight = world.Data.SightRadius + FerryPlan.Reach;
        foreach (var player in world.S.Players)
            if (player.CaveFloor == null && player.Pos.DistanceSquaredTo(at) <= sight * sight) return false;
        return true;
    }

    /// <summary>Seconds a ferry takes to sail in from <paramref name="outward"/> metres out to its landing.</summary>
    private static float SailSeconds(FerryState ferry, float outward) => In(ferry).Seconds(outward);

    /// <summary>Sails a ferry along its lane, in toward its landing or out from it, and holds it short of a boat in its way.</summary>
    private void Sail(FerryState ferry, float dt, int outward) {
        var lane = LaneOf(ferry, LandingOf(ferry));
        while (dt > 0) {
            float step = Math.Min(dt, SubStep);
            dt -= step;
            float speed = (outward > 0 ? Out(ferry) : In(ferry)).Speed(ferry.Out);
            float next = Math.Clamp(ferry.Out + outward * speed * step, 0, lane.End);
            var (at, bow) = lane.Pose(next);
            if (BoatAt(at, bow)) return;
            ferry.Out = next;
            if (next <= 0 || next >= lane.End) return;
        }
    }

    /// <summary>Starts the next traveller off a landed ferry, or onto it once everyone getting off has gone; false when there is nobody to start.</summary>
    private bool Release(FerryState ferry, ref Load load, bool night) {
        var landing = LandingOf(ferry);
        if (load.Off > 0) {
            // Carts stand nearest the ramp and roll off first, then the workers on deck from the bow back, then those in the cabin.
            ITraveller? next = null;
            foreach (var o in world.S.Orders) if (GetsOff(o, ferry, night) && (next == null || o.Spot < next.Spot)) next = o;
            if (next == null) foreach (var w in world.S.Workers) if (GetsOff(w, ferry, night) && (next == null || w.Spot < next.Spot)) next = w;
            if (next == null) return false;
            Span<Vector2> way = stackalloc Vector2[FerryWay.Longest];
            next.PassageStep = FerryWay.Fill(way, landing, next is TradeOrder, next.Spot) - 2;
            next.Passage = Passage.GettingOff;
            load.Off--; load.GettingOff++;
            return true;
        }
        if (load.GettingOff > 0) return false;
        ITraveller? boarder = null;
        foreach (var w in world.S.Workers) if (AtGate(w, ferry, landing, night)) { boarder = w; break; }
        if (boarder == null && load.Carts < FerryPlan.CartSpots.Length)
            foreach (var o in world.S.Orders) if (AtGate(o, ferry, landing, night)) { boarder = o; break; }
        if (boarder == null) return false;
        bool cart = boarder is TradeOrder;
        boarder.Spot = FreeSpot(ferry, cart); boarder.Passage = Passage.Boarding; boarder.PassageStep = 1; boarder.Route.Clear();
        load.Boarding++;
        if (cart) { load.Carts++; load.CartsComing--; } else load.Coming--;
        return true;
    }

    private static bool GetsOff(ITraveller t, FerryState ferry, bool night) =>
        t.Ferry == ferry.Id && t.Passage == Passage.Aboard && !t.TownBound(night);

    private static bool AtGate(ITraveller t, FerryState ferry, in FerryLanding landing, bool night) =>
        t.Ferry == ferry.Id && t.Passage == Passage.ToLanding && t.TownBound(night) &&
        t.Pos.DistanceSquaredTo(landing.Gate) <= GateReach * GateReach;

    /// <summary>
    /// The first free place aboard: for a worker a spot on deck, else the next seat in the cabin; for a cart a place
    /// in its lane.
    /// </summary>
    private int FreeSpot(FerryState ferry, bool cart) {
        Span<bool> taken = stackalloc bool[FerryPlan.DeckSpots.Length];
        int seats = FerryPlan.DeckSpots.Length;
        if (cart) {
            foreach (var o in world.S.Orders)
                if (o.Ferry == ferry.Id && o.Passage is Passage.Aboard or Passage.Boarding && (uint)o.Spot < FerryPlan.CartSpots.Length) taken[o.Spot] = true;
            for (int i = 0; i < FerryPlan.CartSpots.Length; i++) if (!taken[i]) return i;
            return FerryPlan.CartSpots.Length - 1;
        }
        foreach (var w in world.S.Workers) {
            if (w.Ferry != ferry.Id || w.Passage is not (Passage.Aboard or Passage.Boarding)) continue;
            if ((uint)w.Spot < taken.Length) taken[w.Spot] = true; else seats = Math.Max(seats, w.Spot + 1);
        }
        for (int i = 0; i < taken.Length; i++) if (!taken[i]) return i;
        return seats;
    }

    /// <summary>
    /// A ferry out of view has reached Town: those staying there get off, and those coming straight back stay aboard,
    /// which brings the ferry back after <see cref="TownSeconds"/>.
    /// </summary>
    private void ReachTown(FerryState ferry, bool night) {
        bool returning = false;
        foreach (var w in world.S.Workers) returning |= InTown(w, ferry, night);
        foreach (var o in world.S.Orders) returning |= InTown(o, ferry, night);
        ferry.Leg = FerryLeg.Away; ferry.Timer = returning ? TownSeconds : 0;
    }

    /// <summary>Lands one of a ferry's passengers in Town, and returns whether they stay aboard to come back.</summary>
    private static bool InTown(ITraveller t, FerryState ferry, bool night) {
        if (t.Ferry != ferry.Id || t.Passage != Passage.Aboard) return false;
        if (!t.ArriveInTown(night)) return true;
        t.Passage = Passage.Town; t.Ferry = 0;
        return false;
    }

    // ---------- Travellers ----------

    /// <summary>Sets someone off for Town on the ferry that gets them there soonest, counting the walk to it and the wait for it.</summary>
    internal void Depart(ITraveller t) {
        var ferry = Soonest(t, t.Pos, toTown: true);
        t.Ferry = ferry.Id; t.Passage = Passage.ToLanding; t.PassageStep = 0;
        if (ferry.Leg == FerryLeg.Away && ferry.Timer == 0) SailIn(ferry);
    }

    /// <summary>
    /// Brings someone in Town back on the ferry that gets them to <paramref name="destination"/> soonest, counting
    /// those already aboard it and the walk from its landing.
    /// They board once that ferry is at Town, and count as aboard one that has only just entered its lane or that no
    /// player has seen yet, so a crew called at the same moment comes together.
    /// </summary>
    internal void ComeBack(ITraveller t, Vector2 destination) {
        var ferry = Find(t.Ferry) ?? Soonest(t, destination, toTown: false);
        t.Ferry = ferry.Id;
        if (ferry.Leg != FerryLeg.Away && !(ferry.Leg == FerryLeg.Inbound && (ferry.Timer < JoinSeconds || Hidden(PoseOf(ferry).At)))) return;
        t.Spot = FreeSpot(ferry, t is TradeOrder); t.Passage = Passage.Aboard;
        if (ferry.Leg == FerryLeg.Away && ferry.Timer == 0) SailIn(ferry);
    }

    private FerryState Soonest(ITraveller t, Vector2 place, bool toTown) {
        // A Pier finished earlier in this tick has its ferry from here on, and the open shore's takes no one new.
        Muster();
        float speed = t is Worker worker ? worker.WalkSpeed : Carts.Speed, least = float.PositiveInfinity;
        FerryState? best = null;
        foreach (var ferry in All) {
            if (!Serves(ferry)) continue;
            var landing = LandingOf(ferry);
            float walk = place.DistanceTo(landing.Gate) / speed;
            float queue = ferry.Id == Shore ? Aboard(ferry) * ShoreGap : Aboard(ferry) / FerryPlan.Abreast * PierGap;
            float cost = toTown ? Math.Max(walk, ReadyIn(ferry)) : LandsIn(ferry) + queue + walk;
            if (cost < least) { least = cost; best = ferry; }
        }
        return best!;
    }

    private int Aboard(FerryState ferry) {
        int aboard = 0;
        foreach (var w in world.S.Workers) if (w.Ferry == ferry.Id && w.Passage == Passage.Aboard) aboard++;
        return aboard;
    }

    /// <summary>About how many seconds until a ferry lies at its landing to take someone aboard.</summary>
    private static float ReadyIn(FerryState ferry) => ferry.Leg switch {
        FerryLeg.Landed => 0,
        FerryLeg.Inbound => SailSeconds(ferry, ferry.Out),
        FerryLeg.Away => ferry.Timer + SailSeconds(ferry, NearestStart),
        _ => LeaveSeconds(ferry) + TownSeconds + SailSeconds(ferry, NearestStart)
    };

    /// <summary>About how many seconds a ferry that has cast off takes to sail out of view.</summary>
    private static float LeaveSeconds(FerryState ferry) => Math.Max(0, Out(ferry).Seconds(NearestStart) - Out(ferry).Seconds(Math.Min(ferry.Out, NearestStart)));

    /// <summary>About how many seconds until a ferry lands with whoever boards it at Town now.</summary>
    private static float LandsIn(FerryState ferry) => ferry.Leg switch {
        FerryLeg.Away => ferry.Timer + SailSeconds(ferry, NearestStart),
        FerryLeg.Inbound => SailSeconds(ferry, ferry.Out) + RoundSeconds(ferry),
        FerryLeg.Landed => RoundSeconds(ferry),
        _ => LeaveSeconds(ferry) + SailSeconds(ferry, NearestStart)
    };

    /// <summary>About how many seconds a landed ferry takes to cast off, sail out of view and come back in.</summary>
    private static float RoundSeconds(FerryState ferry) => 2 * RampSeconds + Out(ferry).Seconds(NearestStart) + SailSeconds(ferry, NearestStart);

    /// <summary>
    /// About how many seconds are left of a round trip to Town and back to <paramref name="home"/>, for someone who has
    /// or has not yet been there.
    /// </summary>
    internal float TripLeft(ITraveller t, bool back, Vector2 home, float speed) {
        if (t.Passage == Passage.None && back) return t.Pos.DistanceTo(home) / speed;
        var ferry = Find(t.Ferry);
        if (ferry == null) return 0;
        var landing = LandingOf(ferry);
        float ashore = landing.AtPier ? 2 : 2 + FerryLanding.StandOff / (speed * Wading.SlowestPace);
        float walkHome = landing.Gate.DistanceTo(home) / speed;
        if (back) return (t.Passage == Passage.GettingOff ? ashore / 2 : LandsHere(ferry) + ashore) + walkHome;
        float aboard = t.Passage == Passage.Aboard ? 0
            : Math.Max(t.Passage == Passage.ToLanding ? t.Pos.DistanceTo(landing.Gate) / speed : 0, ReadyIn(ferry)) + ashore;
        return aboard + RampSeconds + Out(ferry).Seconds(NearestStart) + TownSeconds + SailSeconds(ferry, NearestStart) + ashore + walkHome;

        static float LandsHere(FerryState ferry) => ferry.Leg switch {
            FerryLeg.Landed => 0,
            FerryLeg.Inbound => SailSeconds(ferry, ferry.Out),
            _ => ferry.Timer + SailSeconds(ferry, NearestStart)
        };
    }

    /// <summary>
    /// Moves someone on with their trip: the walk to the landing, the way onto the ferry, the ride, and the way off
    /// onto ground they can walk.
    /// </summary>
    internal void Advance(ITraveller t, float dt) {
        if (Find(t.Ferry) is not FerryState ferry) {
            // The ferry they chose is gone with its landing: whoever was on the way starts over.
            if (t.Passage != Passage.Town) t.Passage = Passage.None;
            t.Ferry = 0;
            return;
        }
        switch (t.Passage) {
            case Passage.ToLanding:
                if (t is Worker w) world.Walk(w, LandingOf(ferry).Gate, dt);
                else world.Carts.Roll((TradeOrder)t, LandingOf(ferry).Gate, dt, GateReach);
                break;
            case Passage.Boarding: Follow(t, ferry, dt, 1); break;
            case Passage.GettingOff: Follow(t, ferry, dt, -1); break;
            case Passage.Aboard:
                var (at, bow) = PoseOf(ferry);
                t.Pos = FerryPlan.ToWorld(at, bow, FerryWay.Place(t is TradeOrder, t.Spot));
                break;
        }
    }

    /// <summary>Moves someone along the way between the gate and their place aboard: onto the ferry, or off it.</summary>
    private void Follow(ITraveller t, FerryState ferry, float dt, int aboard) {
        var landing = LandingOf(ferry);
        bool cart = t is TradeOrder;
        Span<Vector2> way = stackalloc Vector2[FerryWay.Longest];
        int count = FerryWay.Fill(way, landing, cart, t.Spot);
        float pace = t is Worker worker ? worker.WalkSpeed : Carts.Speed;
        t.PassageStep = Math.Clamp(t.PassageStep, 0, count - 1);
        while (dt > 0) {
            var next = way[t.PassageStep];
            float speed = FerryWay.Stretch(landing.AtPier, aboard > 0 ? t.PassageStep - 1 : t.PassageStep) switch {
                FerryStretch.Hop when !cart => FerryLanding.Hop / HopSeconds,
                FerryStretch.Hop or FerryStretch.Wade => pace * world.WadingPace(t.Pos),
                _ => pace
            };
            float distance = t.Pos.DistanceTo(next);
            if (speed * dt < distance) { t.Pos = t.Pos.MoveToward(next, speed * dt); return; }
            t.Pos = next; dt -= distance / speed;
            if (t.PassageStep == (aboard > 0 ? count - 1 : 0)) {
                t.Passage = aboard > 0 ? Passage.Aboard : Passage.None;
                t.PassageStep = 0;
                if (aboard < 0) { t.Ferry = 0; t.Route.Clear(); }
                return;
            }
            t.PassageStep += aboard;
        }
    }

    /// <summary>Whether someone on a trip is out of sight: in Town, aboard a ferry that is out of view, or in its cabin.</summary>
    public bool Hides(ITraveller t) => t.Passage switch {
        Passage.Town => true,
        Passage.Aboard => Find(t.Ferry) is not FerryState ferry || ferry.Leg == FerryLeg.Away || t is Worker && FerryWay.InCabin(t.Spot),
        _ => false
    };

    // ---------- Boats ----------

    /// <summary>Whether a rowing boat's hull at a spot touches a ferry at <paramref name="at"/> with its ramp down.</summary>
    private static bool Touches(Vector2 at, Vector2 bow, Vector2 hull, Vector2 forward) {
        float reach = FerryPlan.Reach + Boats.HullHalfLength + Boats.HullRadius;
        if (at.DistanceSquaredTo(hull) > reach * reach) return false;
        for (int i = -2; i <= 2; i++)
            if (FerryPlan.Covers(FerryPlan.ToPlan(at, bow, hull + forward * (Boats.HullHalfLength * i / 2)), Boats.HullRadius)) return true;
        return false;
    }

    private bool BoatAt(Vector2 at, Vector2 bow) {
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (Touches(at, bow, boat.Pos, Vector2.FromAngle(boat.Boat!.Heading))) return true;
        return false;
    }

    /// <summary>
    /// Whether a ferry is in the way of a boat's hull at a spot. A hull gliding from the slip to its dock stops only for
    /// a ferry lying at its landing, since a sailing ferry waits for it.
    /// </summary>
    internal bool Blocks(Vector2 hull, Vector2 forward, bool gliding) {
        foreach (var ferry in All) {
            if (ferry.Leg == FerryLeg.Away || gliding && ferry.Leg != FerryLeg.Landed) continue;
            var (at, bow) = PoseOf(ferry);
            if (Touches(at, bow, hull, forward)) return true;
        }
        return false;
    }

    /// <summary>Whether a boat left at a spot would lie where a ferry lands.</summary>
    internal bool LandsAt(Vector2 hull, Vector2 forward) {
        foreach (var ferry in All) {
            if (!Serves(ferry)) continue;
            var landing = LandingOf(ferry);
            if (Touches(landing.Dock, landing.Bow, hull, forward)) return true;
        }
        return false;
    }

    /// <summary>Whether a Pier's ferry is in view or someone is on a trip by it, so the Pier cannot be taken down yet.</summary>
    internal bool Busy(Thing pier) => Find(pier.Id) is FerryState ferry && (ferry.Leg != FerryLeg.Away || Used(ferry));

    // ---------- Saves ----------

    internal static bool Valid(SaveState save) {
        var ids = new HashSet<int>();
        foreach (var ferry in save.Ferries) {
            if (ferry == null || !ids.Add(ferry.Id) || !Enum.IsDefined(ferry.Leg) || !float.IsFinite(ferry.Out) || ferry.Out < 0 ||
                !float.IsFinite(ferry.Timer) || ferry.Timer < 0 || !float.IsFinite(ferry.NextMove) || !ferry.Anchor.IsFinite() || !float.IsFinite(ferry.Rotation)) return false;
            if (ferry.Id != Shore && (save.Things.Find(ferry.Id) is not { Kind: ThingKind.Pier, PierStage: PierStage.Open } pier ||
                pier.Pos != ferry.Anchor || pier.Rotation != ferry.Rotation)) return false;
        }
        foreach (var w in save.Workers) if (!Valid(w, ids)) return false;
        foreach (var o in save.Orders) if (!Valid(o, ids) || !o.Pos.IsFinite()) return false;
        return true;
    }

    private static bool Valid(ITraveller t, HashSet<int> ferries) =>
        Enum.IsDefined(t.Passage) && t.Spot >= 0 && t.PassageStep is >= 0 and < FerryWay.Longest &&
        (t.Ferry == 0 ? t.Passage is Passage.None or Passage.Town : ferries.Contains(t.Ferry));
}
