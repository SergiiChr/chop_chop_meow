using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The crew, berths and movement of wooden boats. The server moves the hull and everyone aboard together.</summary>
public sealed class Boats(World world) {
    internal const int Berths = 3;
    internal const float StepSeconds = 1.2f;
    internal static float SeatShare(PlayerState player, float time) => SeatShare(player.BoatStep, player.BoatStepStarted, time);

    internal static float SeatShare(BoatStep step, float started, float time) {
        float phase = Math.Clamp((time - started) / StepSeconds, 0, 1);
        return step == BoatStep.Leaving ? 1 - phase : phase;
    }

    internal static float AcrossGunwale(float share) => Mathf.SmoothStep(.08f, .78f, share);

    /// <summary>How high a rider's body rises over the boat's side halfway across it, in metres.</summary>
    private const float StepLift = .25f;

    /// <summary>
    /// How high a rider's feet are <paramref name="across"/> of the way over the side, from the shore at
    /// <paramref name="shore"/> metres to the boat's floor at <paramref name="floor"/>: lifted over the gunwale on the way.
    /// </summary>
    internal static float StepHeight(float shore, float floor, float across) =>
        Mathf.Lerp(shore, floor, across) + StepLift * Mathf.Sin(Mathf.Pi * across);

    /// <summary>How high the floor of a boat is under a bench, the rower's or the passenger's, as it floats on the waves now.</summary>
    internal float FloorHeight(Thing boat, int seat, float? recovery = null) =>
        (BoatHullPlan.FloatingPose(boat.Pos, boat.Boat!.Heading, Beach.LevelAtTide(world.Beach.Tide), world.Time,
            BoatHullPlan.Heel(boat.Boat, recovery))
            * new Vector3(0, BoatHullPlan.FloorTop, seat == 0 ? BoatHullPlan.RowerZ : BoatHullPlan.PassengerZ)).Y;

    /// <summary>How high the ground or Pier's deck is where a rider steps aboard from or ashore to.</summary>
    internal float ShoreHeight(Vector2 shore) => world.Piers.Height(shore) ?? -Terrain.BedDepth(shore);

    /// <summary>Where a crossing meets the pier or shore, or the floating floor of the rescue boat.</summary>
    internal float StepStartHeight(PlayerState rider, double time) => rider.BoatStep == BoatStep.Recovering
        ? Beach.LevelAtTide(world.Beach.Tide) + WaterBody.SeaRise(rider.BoatShore, time) + BoatHullPlan.Freeboard + BoatHullPlan.FloorTop
        : ShoreHeight(rider.BoatShore);

    /// <summary>How high a player aboard has their feet: on the boat's floor, or partway over its side.</summary>
    internal float RiderFeet(PlayerState rider) {
        if (world.Find(rider.BoatId) is not { Boat: not null } boat) return world.WalkingHeight(rider.Pos);
        float share = SeatShare(rider, world.Time);
        float floor = FloorHeight(boat, rider.BoatSeat, rider.BoatStep == BoatStep.Recovering ? share : null);
        return rider.BoatStep == BoatStep.None ? floor : StepHeight(StepStartHeight(rider, world.Time), floor, AcrossGunwale(share));
    }

    /// <summary>Walks an end-on approach along the near gunwale, leaving room for the rider on the other bench.</summary>
    internal static Vector2 CrossingPoint(Vector2 shore, Vector2 seat, Vector2 otherSeat, int seatNumber, bool left, float across) {
        var at = shore.Lerp(seat, across);
        var towardOther = (otherSeat - seat).Normalized();
        var side = towardOther.Orthogonal() * ((seatNumber == 0) != left ? 1 : -1);
        var fromOther = at - otherSeat;
        float nearBench = 1 - Mathf.SmoothStep(.18f, .90f, Mathf.Abs(fromOther.Dot(towardOther)));
        float clearance = Math.Max(0, .50f - fromOther.Dot(side));
        return at + side * (clearance * nearBench * Mathf.SmoothStep(0, .18f, across));
    }

    internal static float HandoffShare(PlayerState? rower, float time) => rower is { BoatStep: BoatStep.Leaving }
        ? Mathf.SmoothStep(.38f, .95f, 1 - SeatShare(rower, time)) : 0;

    internal const float HullHalfLength = 1.17f, HullRadius = .425f;
    internal const float ForwardSpeed = 3.1f, ReverseSpeed = 1.45f, TurnRate = 1.35f;
    internal const string FerryLandsHere = "The ferry lands here. Row clear of it to get out.";
    internal const string WorkerAboard = "A worker is fishing from this boat.";
    internal const string RoughWaterWarning = "Waves are rising. Turn back before the boat overturns.";
    internal const string DangerousWaterWarning = "The boat is about to overturn. Row back now!";
    private const float BoardReach = 2.65f, MoorReach = 2.3f;
    private const float DriftSpeed = 1.8f, DriftClearance = 3;
    /// <summary>Metres between one berth and the next along the Pier's side.</summary>
    internal const float BerthSpacing = 4.4f;
    private static readonly Vector2[] BerthOffsets = [new(2.35f, 2.15f), new(2.35f, 2.15f + BerthSpacing), new(2.35f, 2.15f + 2 * BerthSpacing)];

    private static readonly BoatLaunch[] LaunchRoutes = Array.ConvertAll(BerthOffsets, static at => new BoatLaunch(at));
    // A saved timer can outlast its current course when its dock has moved.
    private static readonly float LongestLaunchSeconds = LaunchRoutes.Max(route => route.Seconds);
    // Two sites further apart than the combined reach of their longest courses cannot touch.
    private static readonly float NeighborReachSquared = 4 * LaunchRoutes.Max(route => route.ReachSquared);

    /// <summary>Leaves room for each Pier's three boats to travel from the slip around the neighboring deck.</summary>
    internal static bool LaunchesOverlap(Vector2 position, float rotation, Thing other) {
        if (position.DistanceSquaredTo(other.Pos) > NeighborReachSquared) return false;
        var intoOther = new Transform2D(other.Rotation, other.Pos).Inverse() * new Transform2D(rotation, position);
        var back = intoOther.Inverse();
        foreach (var route in LaunchRoutes) {
            if (route.CrossesDeck(intoOther) || route.CrossesDeck(back)) return true;
            foreach (var nearby in LaunchRoutes)
                if (route.CrossesCourse(intoOther, back, nearby)) return true;
        }
        return false;
    }

    // Existing Piers can leave one another less room than a newly marked site needs.
    private bool CourseClear(Thing pier, int berth) {
        foreach (var other in world.ThingsOf(ThingKind.Pier)) {
            if (other == pier || other.Pos.DistanceSquaredTo(pier.Pos) > NeighborReachSquared) continue;
            var intoOther = new Transform2D(other.Rotation, other.Pos).Inverse() * new Transform2D(pier.Rotation, pier.Pos);
            if (LaunchRoutes[berth].CrossesDeck(intoOther)) return false;
        }
        return true;
    }

    internal int LaunchBerth(Thing pier) {
        int berth = pier.BoatBerth - 1;
        if (!CourseClear(pier, berth)) return OpenBerth(pier);
        return BerthClear(pier, berth) ? berth : -1;
    }

    public Vector2 DockPoint(Thing pier, int berth) => pier.ToWorld(BerthOffsets[berth]);
    public Thing? Docked(Thing pier, int berth) {
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (boat.Boat is { LaunchLeft: 0 } state && state.PierId == pier.Id && state.Berth == berth) return boat;
        return null;
    }

    public int OpenBerth(Thing pier) {
        for (int i = 0; i < Berths; i++)
            if (pier.BoatBerth != i + 1 && BerthClear(pier, i) && CourseClear(pier, i)) return i;
        return -1;
    }

    /// <summary>A boat may have cast off without clearing its berth yet.</summary>
    public bool BerthClear(Thing pier, int berth, Thing? arriving = null) {
        var point = DockPoint(pier, berth);
        var forward = Vector2.FromAngle(pier.Rotation + MathF.PI / 2);
        foreach (var other in world.ThingsOf(ThingKind.Boat))
            if (other != arriving && (other.Boat!.PierId == pier.Id && other.Boat.Berth == berth || HullTouches(point, forward, other))) return false;
        return true;
    }

    // Each hull is a short line between two rounded ends, so boats can lie side by side along a dock.
    private static bool HullTouches(Vector2 point, Vector2 forward, Thing other) {
        if (point.DistanceSquaredTo(other.Pos) > 15) return false;
        var alongOther = Vector2.FromAngle(other.Boat!.Heading) * HullHalfLength;
        var a = other.Pos - alongOther;
        var b = other.Pos + alongOther;
        var bow = point + forward * HullHalfLength;
        var stern = point - forward * HullHalfLength;
        var axis = bow - stern;
        var otherAxis = b - a;
        bool crosses = axis.Cross(a - stern) * axis.Cross(b - stern) < 0 &&
            otherAxis.Cross(stern - a) * otherAxis.Cross(bow - a) < 0;
        return crosses || NearSegment(bow, a, b) || NearSegment(stern, a, b) || NearSegment(a, stern, bow) || NearSegment(b, stern, bow);
    }

    private static bool NearSegment(Vector2 p, Vector2 a, Vector2 b) {
        var axis = b - a;
        var nearest = a + axis * Math.Clamp((p - a).Dot(axis) / axis.LengthSquared(), 0, 1);
        return p.DistanceSquaredTo(nearest) < 4 * HullRadius * HullRadius;
    }

    public bool Arriving(Thing pier, int berth) {
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (boat.Boat is { LaunchLeft: > 0 } state && state.PierId == pier.Id && state.Berth == berth) return true;
        return false;
    }

    internal bool SlipClear(Thing pier) {
        var release = pier.ToWorld(PierSite.Shed + Vector2.Down * PierSite.LaunchDistance);
        var forward = PierSite.Seaward(pier);
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (HullTouches(release, forward, boat)) return false;
        return true;
    }

    internal Thing Launch(Thing pier, int berth) {
        var release = pier.ToWorld(PierSite.Shed + Vector2.Down * PierSite.LaunchDistance);
        var boat = world.Add(ThingKind.Boat, release);
        var state = boat.Boat!;
        state.PierId = pier.Id; state.Berth = berth;
        state.LaunchLeft = LaunchRoutes[berth].Seconds;
        state.Heading = PierSite.Seaward(pier).Angle();
        return boat;
    }

    private void Glide(Thing boat, BoatState state, Thing pier, float dt) {
        var route = LaunchRoutes[state.Berth];
        state.LaunchLeft = Math.Min(state.LaunchLeft, route.Seconds);
        while (dt > 0 && state.LaunchLeft > 0) {
            float step = Math.Min(dt, .05f);
            float left = Math.Max(0, state.LaunchLeft - step);
            var pose = route.Pose(left);
            var forward = pose.X.Rotated(pier.Rotation);
            var next = pier.ToWorld(pose.Origin);
            if (!CanFloat(boat, next, forward)) return;
            boat.Pos = next;
            state.Heading = forward.Angle();
            state.LaunchLeft = left;
            dt -= step;
        }
        if (state.LaunchLeft == 0) world.Say("The boat is in its dock.");
    }

    internal Thing PlaceDocked(Thing pier, int berth) {
        var boat = world.Add(ThingKind.Boat, DockPoint(pier, berth));
        boat.Boat!.Heading = pier.Rotation + MathF.PI / 2;
        boat.Boat.PierId = pier.Id;
        boat.Boat.Berth = berth;
        return boat;
    }

    internal static void Stop(BoatState state) {
        state.Thrust = state.Helm = 0;
        state.Speed = state.TurnSpeed = 0;
    }

    public static Vector2 SeatPoint(Thing boat, int seat) => boat.Pos + Vector2.FromAngle(boat.Boat!.Heading) * (seat == 0 ? -.25f : .75f);

    private PlayerState? Rider(Thing boat, int seat) {
        foreach (var p in world.Players)
            if (p.BoatId == boat.Id && p.BoatSeat == seat) return p;
        return null;
    }

    internal Worker? FishingWorker(Thing boat) {
        foreach (var worker in world.Workers) if (worker.FishingTrip?.BoatId == boat.Id) return worker;
        return null;
    }

    internal bool AvailableToFish(Thing boat) {
        if (FishingWorker(boat) != null || Rider(boat, 0) != null || Rider(boat, 1) != null) return false;
        foreach (var player in world.S.Absent.Values) if (player.BoatId == boat.Id) return false;
        return true;
    }

    internal bool InReach(Thing boat) => boat.Pos.DistanceSquaredTo(world.Player) <= BoardReach * BoardReach;

    public bool Board(Thing boat) {
        if (boat.Boat == null || boat.Boat.LaunchLeft > 0) return false;
        if (boat.Boat.Overturned) return Recover(boat);
        if (world.Busy() || world.Sheltered != 0) return false;
        if (FishingWorker(boat) != null) { world.Say(WorkerAboard); return false; }
        if (!InReach(boat)) { world.Say("Walk closer to the boat."); return false; }
        int seat = Rider(boat, 0) == null ? 0 : 1;
        if (Rider(boat, seat) != null) { world.Say("Both seats are taken."); return false; }
        if (world.Forwarded(Verb.BoardBoat, boat.Id)) return true;
        var p = world.S.Actor;
        p.BoatId = boat.Id; p.BoatSeat = seat;
        p.LastLandingX = p.Pos.X; p.LastLandingY = p.Pos.Y;
        p.Sprinting = false; p.Step = MoveStep.None; p.GatherTarget = 0;
        BeginStep(p, boat, BoatStep.Boarding, p.Pos);
        return true;
    }

    internal static bool Drifting(Thing boat) => boat.Boat!.Overturned && Terrain.Along(boat.Pos) > BoatHullPlan.RoughWaterLimit - DriftClearance + .001f;

    private bool Recover(Thing boat) {
        var p = world.S.Actor;
        if (p.BoatSeat != 1 || p.BoatStep != BoatStep.None || world.Find(p.BoatId) is not { Boat: { } launched } second ||
            Rider(second, 0) is not { BoatStep: BoatStep.None }) {
            world.Say("Bring a second boat with two people. The passenger can recover this boat.");
            return false;
        }
        if (Drifting(boat)) { world.Say("Wait for the overturned boat to drift out of dangerous water."); return false; }
        if (!InReach(boat)) { world.Say("Row alongside the overturned boat."); return false; }
        if (launched.Thrust != 0 || launched.Helm != 0 || Math.Abs(launched.Speed) > .15f || Math.Abs(launched.TurnSpeed) > .15f) {
            world.Say("Stop rowing so the passenger can cross.");
            return false;
        }
        if (world.Forwarded(Verb.BoardBoat, boat.Id)) return true;
        Stop(launched);
        boat.Boat!.RoughSeconds = 0;
        p.BoatId = boat.Id; p.BoatSeat = 0;
        BeginStep(p, boat, BoatStep.Recovering, p.Pos);
        return true;
    }

    public void Row(int thrust, int helm) {
        var p = world.S.Actor;
        if (p.TemperatureCollapsed || p.BoatStep != BoatStep.None || p.BoatSeat != 0 || thrust is < -1 or > 1 || helm is < -1 or > 1 || world.Find(p.BoatId)?.Boat is not BoatState state) return;
        if (world.Forwarded(Verb.RowBoat, p.BoatId, other: helm, count: thrust)) return;
        state.Thrust = thrust; state.Helm = helm;
        if (helm != 0 || thrust != 0) { state.PierId = 0; state.Berth = 0; }
    }

    internal void StopRowing(PlayerState p) {
        if (p.BoatSeat == 0 && world.Find(p.BoatId)?.Boat is BoatState state) Stop(state);
    }

    public bool Leave() {
        var p = world.S.Actor;
        if (p.TemperatureCollapsed || p.BoatStep != BoatStep.None || world.Find(p.BoatId) is not { Boat: not null } boat) return false;
        if (world.Forwarded(Verb.LeaveBoat)) return true;
        if (LandingPoint(boat) is not Vector2 landing) { world.Say("Row alongside a dock or a sandy shore to get out."); return false; }
        // A boat left where a ferry lands would keep it from coming in.
        if (p.BoatSeat == 0 && world.Ferries.LandsAt(boat.Pos, Vector2.FromAngle(boat.Boat!.Heading))) { world.Say(FerryLandsHere); return false; }
        if (p.BoatSeat == 0) {
            Stop(boat.Boat!);
            MoorAtLanding(boat);
        } else {
            p.BoatHandoff = HandoffShare(Rider(boat, 0), world.Time);
        }
        BeginStep(p, boat, BoatStep.Leaving, landing);
        return true;
    }

    private void BeginStep(PlayerState player, Thing boat, BoatStep step, Vector2 shore) {
        player.BoatStep = step;
        player.BoatShore = shore;
        player.BoatStepLeft = (shore - boat.Pos).Dot(Vector2.FromAngle(boat.Boat!.Heading).Orthogonal()) < 0;
        player.BoatStepStarted = world.Time;
        player.Warp++;
    }

    private static void ClearStep(PlayerState player) {
        player.BoatStep = BoatStep.None;
        player.BoatStepStarted = 0;
        player.BoatStepLeft = false;
        player.BoatHandoff = 0;
        player.BoatShore = Vector2.Zero;
    }

    private void FinishLanding(PlayerState player, Thing boat) {
        var landing = player.BoatShore;
        ClearStep(player);
        if (!world.CanStand(landing)) { player.Pos = SeatPoint(boat, player.BoatSeat); player.Warp++; return; }
        StepOut(player, boat);
        player.Pos = landing;
        player.Warp++;
        ReleaseAbsentAtDock(boat, landing);
    }

    /// <summary>When the last live rider leaves at a Pier, returning passengers come back to that landing.</summary>
    private void ReleaseAbsentAtDock(Thing boat, Vector2 landing) {
        if (boat.Boat!.PierId == 0 || Rider(boat, 0) != null || Rider(boat, 1) != null) return;
        foreach (var player in world.S.Absent.Values) {
            if (player.BoatId != boat.Id) continue;
            ClearStep(player);
            player.BoatId = player.BoatSeat = 0;
            player.Pos = landing;
        }
    }

    internal void MoorAtLanding(Thing boat) {
        var (pier, berth) = LandingBerth(boat);
        if (pier == null) return;
        boat.Boat!.PierId = pier.Id;
        boat.Boat.Berth = berth;
    }

    private (Thing? Pier, int Berth) LandingBerth(Thing boat) {
        var state = boat.Boat!;
        if (world.Find(state.PierId) is { Kind: ThingKind.Pier } home) return (home, state.Berth);
        float nearest = MoorReach * MoorReach;
        Thing? pier = null;
        int berth = -1;
        foreach (var site in world.ThingsOf(ThingKind.Pier)) {
            if (site.PierStage != PierStage.Open) continue;
            for (int i = 0; i < Berths; i++) {
                float gap = boat.Pos.DistanceSquaredTo(DockPoint(site, i));
                if (gap > nearest || site.BoatBerth == i + 1 || !BerthClear(site, i, boat)) continue;
                nearest = gap; pier = site; berth = i;
            }
        }
        return (pier, berth);
    }

    /// <summary>Checks the hull against every finished deck, for both rowing and the window's prediction between server updates.</summary>
    internal bool DeckAllows(Thing boat, Vector2 at, Vector2 forward) =>
        DeckAllows(boat, boat.Pos, boat.Boat!.Heading, at, forward);

    private bool DeckAllows(Thing boat, Vector2 previous, float heading, Vector2 at, Vector2 forward) {
        var state = boat.Boat!;
        foreach (var pier in world.ThingsOf(ThingKind.Pier)) {
            if (pier.PierStage != PierStage.Open) continue;
            bool onOwnSlip = state.LaunchLeft > 0 && state.PierId == pier.Id;
            if (!DeckClearance.Allows(pier, previous, heading, at, forward, onOwnSlip)) return false;
        }
        return true;
    }

    private bool CanFloat(Thing boat, Vector2 at, Vector2 forward) {
        return DeckAllows(boat, at, forward) && ClearWater(boat, at, forward);
    }

    private bool ClearWater(Thing boat, Vector2 at, Vector2 forward) {
        var bow = forward * 1.09f;
        if (!Navigable(at - bow) || !Navigable(at + bow)) return false;
        if (world.Ferries.Blocks(at, forward, boat.Boat!.LaunchLeft > 0)) return false;
        foreach (var other in world.ThingsOf(ThingKind.Boat))
            if (other != boat && HullTouches(at, forward, other)) return false;
        return true;
    }

    /// <summary>Checks the swept course of a worker's hull against the same water and obstacles as player rowing.</summary>
    internal bool WorkerPassage(Thing boat, BoatRoute.PoseAtSea from, BoatRoute.PoseAtSea to) {
        if (OffshoreWater.IsDangerous(to.Position, BoatHullPlan.RoughWaterLimit) ||
            !DeckAllows(boat, from.Position, from.Heading, to.Position, Vector2.FromAngle(to.Heading))) return false;
        float turn = Mathf.AngleDifference(from.Heading, to.Heading);
        int steps = Math.Max(1, Mathf.CeilToInt((from.Position.DistanceTo(to.Position) + Math.Abs(turn) * HullHalfLength) / .18f));
        for (int i = 1; i <= steps; i++) {
            float share = i / (float)steps;
            if (!ClearWater(boat, from.Position.Lerp(to.Position, share), Vector2.FromAngle(from.Heading + turn * share))) return false;
        }
        return true;
    }

    internal Vector2? LandingPoint(Thing boat) {
        for (float radius = .4f; radius <= BoardReach; radius += .24f)
            for (int i = 0; i < 24; i++) {
                var point = boat.Pos + Vector2.FromAngle(MathF.Tau * i / 24) * radius;
                if (world.CanStand(point)) return point;
            }
        return null;
    }

    private void StepOut(PlayerState p, Thing boat) {
        bool rower = p.BoatSeat == 0;
        p.BoatSeat = p.BoatId = 0;
        if (!rower) return;
        Stop(boat.Boat!);
        if (Rider(boat, 1) is { BoatStep: not BoatStep.Leaving } passenger) {
            passenger.BoatSeat = 0;
            if (passenger.BoatStep == BoatStep.None) passenger.Pos = SeatPoint(boat, 0);
            passenger.Warp++;
        }
    }

    /// <summary>A lone player resumes their voyage. If another player takes the oars, the returning player can use the other seat.</summary>
    internal void Disconnect(PlayerState p) {
        if (world.Find(p.BoatId) is not { Boat: not null } boat) return;
        if (p.BoatStep == BoatStep.Leaving) { FinishLanding(p, boat); if (p.BoatId == 0) return; }
        ClearStep(p);
        if (p.BoatSeat != 0) return;
        Stop(boat.Boat);
        if (Rider(boat, 1) is not { BoatStep: not BoatStep.Leaving } passenger) return;
        passenger.BoatSeat = 0; passenger.Warp++;
        p.BoatSeat = 1;
        PlaceCrew(boat);
    }

    internal void Rejoin(PlayerState p) {
        if (p.BoatId == 0) return;
        if (p.BoatStep == BoatStep.Leaving && world.CanStand(p.BoatShore)) {
            p.Pos = p.BoatShore;
            p.BoatId = p.BoatSeat = 0;
            ClearStep(p);
            return;
        }
        ClearStep(p);
        if (world.Find(p.BoatId) is { Boat: not null } boat) {
            p.BoatSeat = Rider(boat, 0) == null ? 0 : 1;
            if (Rider(boat, p.BoatSeat) == null) {
                if (p.BoatSeat == 0) Stop(boat.Boat);
                p.Pos = SeatPoint(boat, p.BoatSeat);
                return;
            }
        }
        p.BoatSeat = p.BoatId = 0;
        p.Pos = new Vector2(p.LastLandingX, p.LastLandingY);
    }

    /// <summary>A blast destroys a boat. A player who left the game aboard it comes back where they last landed.</summary>
    internal void Destroy(Thing boat) {
        if (FishingWorker(boat) is Worker worker)
            world.BoatFishing.BoatLost(worker, world.Find(boat.Boat!.PierId));
        foreach (var p in world.S.Absent.Values) {
            if (p.BoatId != boat.Id) continue;
            ClearStep(p);
            p.BoatId = p.BoatSeat = 0;
            p.Pos = new Vector2(p.LastLandingX, p.LastLandingY);
        }
        world.S.Things.Remove(boat);
    }

    internal void FellOverboard(PlayerState p) {
        if (world.Find(p.BoatId) is not { Boat: not null } boat) return;
        ClearStep(p);
        StepOut(p, boat);
        p.Pos = new Vector2(p.LastLandingX, p.LastLandingY);
        p.Warp++;
    }

    internal void Tick(float dt) {
        foreach (var boat in world.ThingsOf(ThingKind.Boat)) {
            var state = boat.Boat!;
            if (state.Overturned) { Drift(boat, state, dt); continue; }
            if (state.LaunchLeft > 0 && world.Find(state.PierId) is Thing pier) { Glide(boat, state, pier, dt); continue; }
            if (state.PierId != 0) continue;
            if (Rider(boat, 0) == null) { SeaRisk(boat, state, boat.Pos, dt); continue; }
            float left = dt;
            // A long simulation tick still checks every stretch of shoreline the hull crosses.
            while (left > 0) {
                if (state.Speed == 0 && state.TurnSpeed == 0 && state.Thrust == 0 && state.Helm == 0) {
                    SeaRisk(boat, state, boat.Pos, left);
                    break;
                }
                float step = Math.Min(left, .05f);
                var before = boat.Pos;
                Step(boat, state, step);
                if (SeaRisk(boat, state, before, step)) break;
                left -= step;
            }
            PlaceCrew(boat);
        }
        foreach (var player in world.Players) {
            if (player.BoatId == 0 || world.Find(player.BoatId) is not { Boat: not null } boat) continue;
            if (player.BoatStep == BoatStep.None) {
                if (player.BoatSeat == 1 && Rider(boat, 0) is { BoatStep: BoatStep.Leaving } rower)
                    player.Pos = SeatPoint(boat, 1).Lerp(SeatPoint(boat, 0), HandoffShare(rower, world.Time));
                continue;
            }
            if (world.Time - player.BoatStepStarted < StepSeconds) {
                float share = AcrossGunwale(SeatShare(player, world.Time));
                var seat = SeatPoint(boat, player.BoatSeat);
                var other = SeatPoint(boat, 1 - player.BoatSeat);
                player.Pos = CrossingPoint(player.BoatShore, seat.Lerp(other, player.BoatHandoff), other, player.BoatSeat, player.BoatStepLeft, share);
            } else if (player.BoatStep == BoatStep.Leaving) FinishLanding(player, boat);
            else { ClearStep(player); player.Pos = SeatPoint(boat, player.BoatSeat); }
        }
    }

    private bool SeaRisk(Thing boat, BoatState state, Vector2 before, float dt) {
        bool dangerous = OffshoreWater.IsDangerous(boat.Pos, BoatHullPlan.RoughWaterLimit);
        if (dangerous && !OffshoreWater.IsDangerous(before, BoatHullPlan.RoughWaterLimit)) WarnCrew(boat, DangerousWaterWarning);
        else if (OffshoreWater.WarnsAt(boat.Pos) && !OffshoreWater.WarnsAt(before)) WarnCrew(boat, RoughWaterWarning);
        state.RoughSeconds = dangerous ? Math.Min(BoatState.OverturnSeconds, state.RoughSeconds + dt) : 0;
        if (!state.Overturned) return false;
        Stop(state);
        foreach (var p in world.Players) if (p.BoatId == boat.Id) world.Deaths.Drown(p);
        foreach (var p in world.S.Absent.Values) if (p.BoatId == boat.Id) world.Deaths.Drown(p);
        return true;
    }

    private void WarnCrew(Thing boat, string message) {
        foreach (var p in world.Players) {
            if (p.BoatId != boat.Id) continue;
            using var acting = world.ActAs(p);
            world.Say(message);
        }
    }

    private void Drift(Thing boat, BoatState state, float dt) {
        if (!Drifting(boat)) return;
        var forward = Vector2.FromAngle(state.Heading);
        float reach = Terrain.Along(boat.Pos) - (BoatHullPlan.RoughWaterLimit - DriftClearance);
        while (dt > 0 && reach > .001f) {
            float step = Math.Min(dt, .05f);
            float move = Math.Min(DriftSpeed * step, reach);
            var next = boat.Pos - Terrain.Seaward * move;
            if (!CanFloat(boat, next, forward)) return;
            boat.Pos = next;
            reach -= move;
            dt -= step;
        }
    }

    private void Step(Thing boat, BoatState state, float dt) {
        state.Speed = Mathf.MoveToward(state.Speed, state.Thrust * (state.Thrust < 0 ? ReverseSpeed : ForwardSpeed), dt * 2.2f);
        state.TurnSpeed = Mathf.MoveToward(state.TurnSpeed, state.Helm * TurnRate, dt * 3.2f);
        float heading = Mathf.Wrap(state.Heading + state.TurnSpeed * dt, -MathF.PI, MathF.PI);
        var forward = Vector2.FromAngle(heading);
        var next = boat.Pos + forward * (state.Speed * dt);
        if (CanFloat(boat, next, forward)) {
            state.Heading = heading;
            boat.Pos = next;
            return;
        }
        // A bow against the sand can still swing out, and a hull alongside another can back away.
        if (CanFloat(boat, boat.Pos, forward)) state.Heading = heading;
        else state.TurnSpeed = 0;
        forward = Vector2.FromAngle(state.Heading);
        next = boat.Pos + forward * (state.Speed * dt);
        if (CanFloat(boat, next, forward)) boat.Pos = next;
        else state.Speed = 0;
    }

    private static bool Navigable(Vector2 p) {
        float along = Terrain.Along(p), across = Terrain.Across(p);
        if (along > OffshoreWater.NavigationEnd || Math.Abs(across) > 72 || !Terrain.Sea(p) || SandIsland.Dry(p)) return false;
        // The mountains taper into the sea at the ends of the beach. Beyond their toes the water is open again.
        return Terrain.FromMountains(p) >= 0 || along >= Terrain.Coast(across) + MountainShape.HeadlandLength ||
            MountainShape.Surface(p) < Terrain.FloorDepth(p);
    }

    private void PlaceCrew(Thing boat) {
        foreach (var p in world.Players) if (p.BoatId == boat.Id && p.BoatStep == BoatStep.None) p.Pos = SeatPoint(boat, p.BoatSeat);
    }

    internal static bool Valid(SaveState save) {
        var occupied = new HashSet<(int, int)>();
        foreach (var thing in save.Things) {
            if (thing.Kind != ThingKind.Boat) { if (thing.Boat != null) return false; continue; }
            if (thing.Boat is not BoatState state || !thing.Pos.IsFinite() || !float.IsFinite(state.Heading) ||
                !float.IsFinite(state.Speed) || !float.IsFinite(state.TurnSpeed) || state.Helm is < -1 or > 1 || state.Thrust is < -1 or > 1 ||
                state.FishingNet < 0 || state.FishingNet >= save.NextId ||
                !float.IsFinite(state.RoughSeconds) || state.RoughSeconds is < 0 or > BoatState.OverturnSeconds) return false;
            if (state.RoughSeconds > 0 && state.PierId != 0 || state.Overturned &&
                (state.Speed != 0 || state.TurnSpeed != 0 || state.Thrust != 0 || state.Helm != 0)) return false;
            if (!float.IsFinite(state.LaunchLeft) || state.LaunchLeft < 0 || state.LaunchLeft > 0 &&
                (state.PierId == 0 || state.Berth is < 0 or >= Berths || state.LaunchLeft > LongestLaunchSeconds)) return false;
            if (state.PierId == 0) continue;
            if (state.Berth is < 0 or >= Berths || save.Things.Find(state.PierId) is not { Kind: ThingKind.Pier, PierStage: PierStage.Open } ||
                !occupied.Add((state.PierId, state.Berth))) return false;
        }
        foreach (var p in save.Absent.Values) {
            if (p.BoatId != 0 && (p.BoatSeat is < 0 or > 1 || save.Things.Find(p.BoatId)?.Boat is not { Overturned: false })) return false;
            if (!Enum.IsDefined(p.BoatStep) || p.BoatStep != BoatStep.None && (p.BoatId == 0 ||
                !p.BoatShore.IsFinite() || !float.IsFinite(p.BoatHandoff) || p.BoatHandoff is < 0 or > 1 || !float.IsFinite(p.BoatStepStarted) || p.BoatStepStarted > save.Time)) return false;
        }
        return true;
    }
}
