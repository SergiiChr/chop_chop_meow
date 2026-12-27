using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Sends an assigned worker out from a Pier to work a real net, then returns them to the dock with their catch.</summary>
internal sealed class BoatFishing(World world) {
    private const float WorkReach = 3, DockReach = .7f, RetrySeconds = 1;
    private Boats Boats => world.Boats;
    private FishNets Nets => world.FishNets;

    internal bool Work(Worker worker, Thing boat, float dt) {
        if (boat.Boat is not { PierId: > 0, LaunchLeft: 0, Overturned: false } state ||
            world.Find(state.PierId) is not { Kind: ThingKind.Pier, PierStage: PierStage.Open } pier) {
            worker.Status = "Needs a boat docked at a Pier";
            return false;
        }
        if (!Boats.AvailableToFish(boat)) { worker.Status = "Boat is occupied"; return false; }

        var ownNet = Nets.Find(state.FishingNet);
        if (ownNet is FishNet filling && !Nets.Ready(filling)) { worker.Status = "Waiting for the Nettle fish net to fill"; return false; }
        if (ownNet is FishNet reserved && LiftReserved(reserved.Id)) { worker.Status = "Waiting for another worker to lift the Nettle fish net"; return false; }
        int lift = ownNet?.Id ?? 0;
        var target = ownNet?.Position ?? Vector2.Zero;
        if (lift == 0) {
            float nearest = float.PositiveInfinity;
            foreach (var net in Nets.Deployed) {
                float gap = boat.Pos.DistanceSquaredTo(net.Position);
                if (gap >= nearest || !Nets.Ready(net) || LiftReserved(net.Id)) continue;
                lift = net.Id;
                target = net.Position;
                nearest = gap;
            }
        }
        if (lift != 0) {
            if (!world.HandsFree(worker, dt)) return true;
            if (worker.Tool != "") { worker.Status = "Needs an empty tool slot to lift the Nettle fish net"; return false; }
        } else {
            var kit = world.Equip(worker, FishNets.Item, boat, dt);
            if (kit != World.Kit.Ready) return kit == World.Kit.Busy;
            if (worker.ToolSlot.Free(FishNets.Item) == 0) { worker.Status = "Waiting for the player to let go of the Nettle fish net"; return false; }
        }

        worker.Status = "Walking to the fishing boat";
        if (Boats.LandingPoint(boat) is not Vector2 shore) { worker.Status = "No clear place to board the fishing boat"; return false; }
        if (!world.Walk(worker, shore, dt, .12f, exact: true)) return true;
        if (world.Time < worker.FishingRetry) { worker.Status = "Waiting for a clear route to a sea fish school"; return false; }

        BoatRoute? route = null;
        if (lift != 0) {
            route = BoatRoute.Find(Boats, boat, target, WorkReach);
        } else {
            // Try the nearest open school first. Another crew may have set a net there while this worker fetched theirs.
            var schools = world.FishSchools.All;
            Span<bool> tried = stackalloc bool[schools.Length];
            tried.Clear();
            for (int attempt = 0; attempt < schools.Length && route == null; attempt++) {
                int closest = -1;
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < schools.Length; i++) {
                    var school = schools[i];
                    if (tried[i] || school.Water != FishingWater.Sea) continue;
                    float gap = boat.Pos.DistanceSquaredTo(school.Center);
                    if (gap >= nearest || world.FishSchools.WaterAt(school.Center) != FishingWater.Sea || Nets.At(school.Center) || SettingAt(school.Center) ||
                        OffshoreWater.IsDangerous(school.Center, BoatHullPlan.RoughWaterLimit)) continue;
                    nearest = gap;
                    closest = i;
                }
                if (closest < 0) break;
                tried[closest] = true;
                target = schools[closest].Center;
                route = BoatRoute.Find(Boats, boat, target, WorkReach);
            }
        }
        if (route == null) {
            worker.FishingRetry = world.Time + RetrySeconds;
            worker.Status = "Waiting for a clear route to a sea fish school";
            return false;
        }
        worker.FishingTrip = new() {
            BoatId = boat.Id,
            PierId = pier.Id,
            Berth = state.Berth,
            LiftNetId = lift,
            TargetX = target.X,
            TargetY = target.Y,
            Route = route
        };
        BeginCrossing(worker.FishingTrip, boat, worker.Pos, BoatFishingPhase.Boarding);
        worker.Status = "Boarding the fishing boat";
        return true;
    }

    private bool LiftReserved(int net) {
        foreach (var worker in world.Workers)
            if (worker.FishingTrip is { Phase: BoatFishingPhase.Boarding or BoatFishingPhase.Outbound } trip && trip.LiftNetId == net) return true;
        return false;
    }

    private bool SettingAt(Vector2 position) {
        foreach (var worker in world.Workers)
            if (worker.FishingTrip is { LiftNetId: 0, Phase: BoatFishingPhase.Boarding or BoatFishingPhase.Outbound } trip && trip.Target == position) return true;
        return false;
    }

    internal void Tick(Worker worker, BoatFishingTrip trip, float dt) {
        if (world.Find(trip.BoatId) is not { Boat: { } state } boat) { BoatLost(worker, world.Find(trip.PierId)); return; }
        if (Nets.Handling(trip) != null) return;
        trip.FishNetHandling = null;
        if (trip.Step != BoatStep.None) {
            worker.Status = trip.Step == BoatStep.Boarding ? "Boarding the fishing boat" : "Stepping ashore from the fishing boat";
            if (world.Time - trip.CrossingStarted < Boats.StepSeconds) {
                float share = Boats.AcrossGunwale(Boats.SeatShare(trip.Step, trip.CrossingStarted, world.Time));
                worker.Pos = Boats.CrossingPoint(trip.Shore, Boats.SeatPoint(boat, 0), Boats.SeatPoint(boat, 1), 0, trip.CrossesLeft, share);
                return;
            }
            if (trip.Step == BoatStep.Leaving) {
                if (!world.CanStand(trip.Shore)) { BeginReturn(trip, state); return; }
                worker.Pos = trip.Shore;
                worker.FishingTrip = null;
                worker.InHand = null;
                worker.ReadAgain = 0;
                boat.Rounds++;
                return;
            }
            trip.Phase = BoatFishingPhase.Outbound;
            worker.Pos = Boats.SeatPoint(boat, 0);
        }

        if (trip.Phase == BoatFishingPhase.Outbound && (
            !World.HasDuty(worker, boat.Id, JobKind.NetFishing) || !world.OnDuty(worker) || worker.WageDebt > 0 ||
            worker.Errand != PriceErrand.None || world.Find(trip.PierId) == null ||
            trip.LiftNetId != 0 && Nets.Find(trip.LiftNetId) == null ||
            trip.LiftNetId == 0 && (worker.ToolSlot.Free(FishNets.Item) == 0 || Nets.At(trip.Target))))
            BeginReturn(trip, state);

        if (trip.Phase == BoatFishingPhase.Outbound) {
            worker.Status = trip.LiftNetId != 0 ? "Rowing to lift the Nettle fish net" : "Rowing to a sea fish school";
            trip.Route ??= BoatRoute.Find(Boats, boat, trip.Target, WorkReach);
            bool onCourse = trip.Route != null && Row(boat, trip, dt);
            worker.Pos = Boats.SeatPoint(boat, 0);
            if (onCourse) {
                if (!trip.Route!.Arrived) return;
                trip.FishNetHandling = trip.LiftNetId != 0 ? Nets.Retrieve(worker, boat, trip.LiftNetId) : Nets.Set(worker, boat, trip.Target);
                if (trip.FishNetHandling is { } handling) {
                    if (!handling.Collecting) state.FishingNet = handling.NetId;
                    worker.Status = handling.Collecting ? "Lifting the Nettle fish net" : "Setting the Nettle fish net";
                }
            }
            BeginReturn(trip, state);
            return;
        }

        worker.Status = worker.Bag[FishingRod.RawFish] > 0 ? "Rowing back with Raw fish" : "Rowing back to the Pier";
        if (trip.Route == null && world.Time >= trip.RetryAt) {
            if (TryLand(trip, boat)) return;
            trip.Route = RouteHome(trip, boat);
            trip.RetryAt = world.Time + RetrySeconds;
        }
        if (trip.Route == null) { worker.Status = "Waiting for a clear landing for the fishing boat"; return; }
        if (Row(boat, trip, dt) && !trip.Route.Arrived) { worker.Pos = Boats.SeatPoint(boat, 0); return; }
        Boats.Stop(state);
        worker.Pos = Boats.SeatPoint(boat, 0);
        trip.Route = null;
        TryLand(trip, boat);
    }

    private static void BeginReturn(BoatFishingTrip trip, BoatState state) {
        trip.Phase = BoatFishingPhase.Returning;
        trip.Route = null;
        trip.RetryAt = 0;
        Boats.Stop(state);
    }

    private bool Row(Thing boat, BoatFishingTrip trip, float dt) {
        if (trip.Route!.Arrived) return true;
        boat.Boat!.PierId = 0;
        boat.Boat.Berth = 0;
        return trip.Route.Row(Boats, boat, dt);
    }

    private BoatRoute? RouteHome(BoatFishingTrip trip, Thing boat) {
        if (world.Find(trip.PierId) is Thing home) {
            var route = RouteToPier(boat, home, trip.Berth);
            if (route != null) return route;
        }
        foreach (var pier in world.ThingsOf(ThingKind.Pier)) {
            if (pier.PierStage != PierStage.Open) continue;
            for (int berth = 0; berth < Boats.Berths; berth++) {
                if (pier.Id == trip.PierId && berth == trip.Berth) continue;
                if (RouteToPier(boat, pier, berth) is BoatRoute route) return route;
            }
        }
        // If the Pier was destroyed while the worker was out, row back to the mainland beach.
        if (world.Find(trip.PierId) == null) {
            float across = Terrain.Across(trip.Shore);
            var beach = Terrain.Point(Terrain.Waterline(across) + 1.3f, across);
            return BoatRoute.Find(Boats, boat, beach, DockReach);
        }
        return null;
    }

    private BoatRoute? RouteToPier(Thing boat, Thing pier, int berth) =>
        pier.BoatBerth == berth + 1 || !Boats.BerthClear(pier, berth, boat) ? null
        : BoatRoute.Find(Boats, boat, Boats.DockPoint(pier, berth), DockReach, PierSite.Seaward(pier).Angle());

    private bool TryLand(BoatFishingTrip trip, Thing boat) {
        if (world.Ferries.LandsAt(boat.Pos, Vector2.FromAngle(boat.Boat!.Heading)) || Boats.LandingPoint(boat) is not Vector2 ashore) return false;
        Boats.MoorAtLanding(boat);
        if (boat.Boat.PierId == 0 && (world.Find(trip.PierId) != null || SandIsland.Dry(ashore))) return false;
        Boats.Stop(boat.Boat);
        BeginCrossing(trip, boat, ashore, BoatFishingPhase.Landing);
        return true;
    }

    private void BeginCrossing(BoatFishingTrip trip, Thing boat, Vector2 shore, BoatFishingPhase phase) {
        trip.Phase = phase;
        trip.Shore = shore;
        trip.CrossingStarted = world.Time;
        trip.CrossesLeft = (shore - boat.Pos).Dot(Vector2.FromAngle(boat.Boat!.Heading).Orthogonal()) < 0;
    }

    internal void BoatLost(Worker worker, Thing? pier) {
        worker.Pos = pier != null ? PierSite.Approach(pier) : Terrain.Spawn;
        worker.FishingTrip = null;
        worker.Route.Clear();
    }

    internal void StopBoat(Worker worker) {
        if (worker.FishingTrip is BoatFishingTrip trip && world.Find(trip.BoatId)?.Boat is BoatState boat) Boats.Stop(boat);
    }

    internal static bool Valid(SaveState save) {
        var occupied = new HashSet<int>();
        foreach (var worker in save.Workers) {
            if (worker.FishingTrip is not BoatFishingTrip trip) continue;
            if (!occupied.Add(trip.BoatId) || save.Things.Find(trip.BoatId) is not { Boat: { Overturned: false, LaunchLeft: 0 } } boat ||
                !Enum.IsDefined(trip.Phase) || !trip.Shore.IsFinite() || !trip.Target.IsFinite() || trip.Berth is < 0 or >= Boats.Berths ||
                trip.PierId <= 0 || trip.PierId >= save.NextId || trip.LiftNetId < 0 || trip.LiftNetId >= save.NextId ||
                OffshoreWater.IsDangerous(boat.Pos, BoatHullPlan.RoughWaterLimit) ||
                OffshoreWater.IsDangerous(trip.Target, BoatHullPlan.RoughWaterLimit) ||
                !Beach.Covered(trip.Target, 1) ||
                !float.IsFinite(trip.CrossingStarted) || trip.CrossingStarted < 0 || trip.CrossingStarted > save.Time ||
                worker.Passage != Passage.None || !ValidHandling(trip, save) ||
                save.Absent.Values.Any(player => player.BoatId == trip.BoatId)) return false;
        }
        return true;
    }

    private static bool ValidHandling(BoatFishingTrip trip, SaveState save) =>
        trip.FishNetHandling is not { } handling ||
        trip.Phase == BoatFishingPhase.Returning && handling.BoatId == trip.BoatId && handling.Position == trip.Target &&
        handling.NetId > 0 && handling.NetId < save.NextId &&
        float.IsFinite(handling.StartedAt) && handling.StartedAt >= 0 && handling.StartedAt <= save.Time &&
        (handling.Collecting ? handling.NetId == trip.LiftNetId && handling.Caught == FishNets.CatchSize
            : trip.LiftNetId == 0 && handling.Caught == 0);
}
