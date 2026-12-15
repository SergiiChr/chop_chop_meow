using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Two people reserve a grounded load, meet at its ends, then carry it as one until it is set down.</summary>
public sealed class HeavyCarry(World world) {
    public const float WorkerTakesOverAfter = .5f;
    private const float Pace = 1.35f, ApproachReach = .05f, IntentTimeout = .25f, WalkLimit = 45;
    private readonly List<Carry> active = [];
    private readonly WalkSearch approach = new(world);

    private sealed class Carry(Thing thing, CarryClearance clearance, PlayerState orderedBy, PlayerState? player, Worker? first, Worker second, bool playerAtFarEnd, CarryPose destination, Thing? mine = null, int supportDepth = 0, Thing? station = null) {
        internal readonly Thing Thing = thing;
        internal readonly CarryClearance Clearance = clearance;
        internal HeavyLoad Load => Clearance.Load;
        internal readonly PlayerState OrderedBy = orderedBy;
        internal readonly PlayerState? Player = player;
        internal readonly Worker? First = first;
        internal readonly Worker Second = second;
        internal readonly bool PlayerAtFarEnd = playerAtFarEnd;
        internal readonly CarryPose Destination = destination;
        internal readonly Thing? Mine = mine;
        internal readonly int SupportDepth = supportDepth;
        internal float Fitting;
        internal bool AlignAtDestination;
        internal readonly Thing? Station = station;
        internal readonly List<Vector2> PlayerWalk = [];
        internal readonly List<CarryPose> Route = [];
        internal HeavyCarryRoute? Search;
        internal int Waypoint;
        internal float WalkedFor, IdleFor = player == null ? WorkerTakesOverAfter : 0, IntentLeft;
        internal bool RouteBlocked;
        internal Vector2 Intent;
        internal CarryPose Pose => new(Thing.Pos, Thing.Rotation);
    }

    /// <summary>The load this actor actually holds, after both carriers have reached their ends.</summary>
    internal Thing? InHands(int carryId) => carryId != 0 && world.Find(carryId) is { HeavyCarried: true } thing ? thing : null;

    /// <summary>Whether a worker may set out for a load right now. A worker who is using their hands finishes that task first.</summary>
    private bool CanJoin(Worker w) => w.Health > 0 && w.HeavyCarryId == 0 && w.SurfaceCrossing.Crossing == null && StillAvailable(w);

    private bool StillAvailable(Worker w) => world.OnDuty(w) && w.Passage == Passage.None &&
        w.Errand == PriceErrand.None && w.WageDebt <= 0 && w.Bag.Count == 0 && w.WaterAction == WorkerWaterAction.None &&
        w.WorkState != WorkerWorkState.Boatbuilding;

    /// <summary>Orders the nearest available workers to carry a load. With the player at one end, only one worker is called.</summary>
    public bool Start(Thing thing, Vector2 destination, bool withPlayer, Thing? station = null) {
        if (HeavyLoad.Of(thing.Kind) is not HeavyLoad load || !destination.IsFinite() || world.Find(thing.Id) != thing) return false;
        if (world.Busy() || world.Forwarded(Verb.StartHeavyCarry, thing.Id, other: station?.Id ?? 0, count: withPlayer ? 1 : 0, at: destination)) return false;
        if (!world.Reaches(thing)) { world.Say("Walk closer to the load first."); return false; }
        var endPose = new CarryPose(destination, thing.Rotation);
        var supplyMine = station?.Kind == ThingKind.Mine ? station : null;
        var sawmill = station?.Kind == ThingKind.Sawmill ? station : null;
        if (station != null && (world.Find(station.Id) != station || supplyMine == null && sawmill == null)) return false;
        if (sawmill != null) {
            if (thing.Kind != ThingKind.Log) return false;
            if (!Sawmill.ReadyForLog(sawmill) || active.Exists(carry => carry.Station == sawmill)) {
                world.Say("The Sawmill already has a Log coming or on its loading skids.");
                return false;
            }
            endPose = SawmillSite.Delivery(sawmill);
            destination = endPose.At;
        }
        if (supplyMine != null) {
            if (thing.Kind != ThingKind.SteelBeam || !world.Schematics.MetalworkingRevealed || !MineSteelSupports.CanSupply(supplyMine)) return false;
            endPose = MineSteelSupports.SupplyPose(supplyMine, thing);
            destination = endPose.At;
            if (world.Mines.Steel.Supplied(supplyMine) > 0 || active.Exists(c => c.Destination.At == destination)) {
                world.Say("Mine Supply already has a Steel beam or a delivery on the way.");
                return false;
            }
        }
        if (!world.CanStandDry(destination) || world.WaterDepth(destination) > .04f || sawmill == null && destination.DistanceSquaredTo(thing.Pos) < .09f) {
            world.Say("Choose a different spot on open, dry ground."); return false;
        }
        if (thing.HeavyOrderBy != 0) { world.Say("This load is already spoken for."); return false; }
        if (withPlayer && (Barrel.In(world.S.Actor.Backpack) != null || world.S.Actor.CaveFloor != null)) {
            world.Say("You need both hands free on the surface."); return false;
        }
        var clearance = new CarryClearance(world, load);
        if (sawmill != null && !clearance.Fits(endPose)) {
            world.Say("Leave room for both carriers at the Sawmill’s loading skids."); return false;
        }
        if (!clearance.Fits(new(thing.Pos, thing.Rotation))) { world.Say("There is not enough room at both ends to lift this load."); return false; }
        if (supplyMine != null && !clearance.Fits(endPose)) {
            world.Say("Clear the approach in front of the mine before delivering the beam.");
            return false;
        }
        var player = withPlayer ? world.S.Actor : null;
        var near = load.End(thing.Pos, thing.Rotation, false);
        var far = load.End(thing.Pos, thing.Rotation, true);
        bool playerAtFarEnd = player != null && player.Pos.DistanceSquaredTo(far) < player.Pos.DistanceSquaredTo(near);
        if (playerAtFarEnd) (near, far) = (far, near);
        var first = player == null ? Nearest(near) : null;
        var second = Nearest(far, first);
        if (second == null || player == null && first == null) { world.Say(withPlayer ? "An available worker is needed at the other end." : "Two available workers are needed."); return false; }
        if (!Strength.Meets(load.Weight, [player?.Strength ?? first!.Strength, second.Strength])) {
            world.Say("The carriers need more Strength."); return false;
        }
        var carry = new Carry(thing, clearance, world.S.Actor, player, first, second, playerAtFarEnd, endPose, station: station) {
            AlignAtDestination = station != null
        };
        if (player != null) {
            var result = approach.Begin(player.Pos, near, carry.PlayerWalk, exact: true, LedgeRule.HandsFull, wholeWalk: true);
            if (result == WalkSearch.Result.Searching) result = approach.Continue(carry.PlayerWalk, 4096);
            if (result != WalkSearch.Result.Found) { world.Say("There is no open walk to this end of the load."); return false; }
            world.ResetGather();
            world.Release();
            GroundHoles.Clear(player);
            BucketPouring.Clear(player);
            player.Swing = null;
            player.HeavyCarryId = thing.Id;
            player.Sprinting = false;
            player.Warp++;
        }
        Reserve(carry);
        if (supplyMine != null) world.Say("The crew will deliver the Steel beam to the mine’s Supply.");
        return true;
    }

    internal bool StartMineSupport(Thing beam, Worker miner, Thing mine, int depth, CarryPose destination) {
        if (!CanJoin(miner) || beam.HeavyOrderBy != 0 || mine.MineFittingBeam != 0) return false;
        var load = HeavyLoad.Of(beam.Kind)!.Value;
        var near = load.End(beam.Pos, beam.Rotation, false);
        var far = load.End(beam.Pos, beam.Rotation, true);
        bool minerAtFar = miner.Pos.DistanceSquaredTo(far) < miner.Pos.DistanceSquaredTo(near);
        var helper = Nearest(minerAtFar ? near : far, miner);
        if (helper == null || !Strength.Meets(load.Weight, [miner.Strength, helper.Strength])) return false;
        var clearance = new CarryClearance(world, load);
        if (!clearance.Fits(new(beam.Pos, beam.Rotation)) || !clearance.Fits(destination)) {
            miner.Status = World.BlockedPath;
            return false;
        }
        var carry = new Carry(beam, clearance, world.S.Actor, null, miner, helper, minerAtFar, destination, mine, depth) {
            AlignAtDestination = true
        };
        mine.MineFittingBeam = beam.Id;
        Reserve(carry);
        return true;
    }

    private void Reserve(Carry carry) {
        Reserve(carry.First, carry.Thing.Id);
        Reserve(carry.Second, carry.Thing.Id);
        carry.Thing.HeavyOrderBy = carry.OrderedBy.Id;
        active.Add(carry);
    }

    private Worker? Nearest(Vector2 end, Worker? except = null) {
        Worker? found = null;
        float distance = float.PositiveInfinity;
        foreach (var worker in world.Workers) {
            if (worker == except || !CanJoin(worker)) continue;
            float apart = worker.Pos.DistanceSquaredTo(end);
            if (apart >= distance) continue;
            found = worker; distance = apart;
        }
        return found;
    }

    private static void Reserve(Worker? worker, int load) {
        if (worker == null) return;
        worker.HeavyCarryId = load;
        worker.Route.Clear();
        worker.RouteRetry = 0;
    }

    /// <summary>Sets a load down in its last clear position, or cancels the walk to pick it up.</summary>
    public void Stop(int load) {
        if (world.Forwarded(Verb.StopHeavyCarry, load)) return;
        int i = active.FindIndex(carry => carry.Thing.Id == load && carry.OrderedBy == world.S.Actor);
        if (i >= 0) Finish(i);
    }

    /// <summary>Gives the carrying player control in the direction of their movement keys.</summary>
    public void Steer(Vector2 direction) {
        var player = world.S.Actor;
        player.HeavyCarryDirection = direction;
        if (!world.Remote) Intent(player, player.HeavyCarryId, direction);
    }

    internal void Intent(PlayerState player, int id, Vector2 direction) {
        if (id == 0 || player.HeavyCarryId != id || !direction.IsFinite()) return;
        var carry = active.Find(c => c.Player == player && c.Thing.Id == id);
        if (carry == null) return;
        carry.Intent = direction.LimitLength();
        carry.IntentLeft = IntentTimeout;
    }

    internal void Rejoin(PlayerState player) {
        foreach (var carry in active)
            if (carry.OrderedBy == player) carry.Thing.HeavyOrderBy = player.Id;
    }

    internal void Release(PlayerState player) {
        for (int i = active.Count - 1; i >= 0; i--) if (active[i].Player == player) Finish(i);
    }

    internal void Tick(float dt) {
        for (int i = active.Count - 1; i >= 0; i--) {
            var carry = active[i];
            if (!Valid(carry)) { Finish(i); continue; }
            if (carry.Thing.HeavyCarried) {
                if (Move(carry, dt)) Finish(i, delivered: AtDestination(carry));
            } else if (Approach(carry, dt)) Finish(i);
        }
    }

    private bool Valid(Carry carry) => world.Find(carry.Thing.Id) == carry.Thing &&
        (carry.Station == null || world.Find(carry.Station.Id) == carry.Station) &&
        Valid(carry.Second) && (carry.First == null || Valid(carry.First)) &&
        (carry.Mine == null || world.Find(carry.Mine.Id) == carry.Mine && MineSteelSupports.CanFit(carry.Mine, carry.SupportDepth)
            && World.HasDuty(carry.First!, carry.Mine.Id, JobKind.Mine)) &&
        (carry.Player == null || (carry.Player.Health > 0 && carry.Player.RespawnIn <= 0 && !carry.Player.Mauled && carry.Player.CaveFloor == null));

    private bool Valid(Worker worker) => world.Workers.Contains(worker) && worker.Health > 0 && StillAvailable(worker);

    private bool Approach(Carry carry, float dt) {
        var pose = carry.Pose;
        var near = carry.Load.End(pose.At, pose.Angle, carry.PlayerAtFarEnd);
        var far = carry.Load.End(pose.At, pose.Angle, !carry.PlayerAtFarEnd);
        carry.WalkedFor += dt;
        if (!carry.Clearance.Fits(pose) || carry.WalkedFor >= WalkLimit) {
            Tell(carry, "The carriers could not get to both ends."); return true;
        }
        bool first = carry.Player is PlayerState player ? WalkPlayer(carry, player, dt) : WalkWorker(carry.First!, near, dt);
        bool second = WalkWorker(carry.Second, far, dt);
        if (!first || !second || carry.First?.SurfaceCrossing.Crossing != null || carry.Second.SurfaceCrossing.Crossing != null) return false;
        Place(carry, pose);
        carry.Thing.HeavyCarried = true;
        Status(carry, "Carrying ");
        return false;
    }

    private bool WalkPlayer(Carry carry, PlayerState player, float dt) {
        var route = carry.PlayerWalk;
        if (route.Count == 0) return true;
        var there = player.Pos.MoveToward(route[0], World.WorkerSpeed * dt);
        if (!world.CanStand(there) || !SurfaceCrossing.RouteOpen(world, player.Pos, there, LedgeRule.HandsFull)) return false;
        player.Pos = there;
        if (there == route[0]) route.RemoveAt(0);
        return route.Count == 0;
    }

    private bool WalkWorker(Worker worker, Vector2 at, float dt) {
        worker.WorkState = WorkerWorkState.Idle;
        worker.Status = "Walking to the load";
        return world.Walk(worker, at, dt, ApproachReach, exact: true);
    }

    private bool Move(Carry carry, float dt) {
        var from = carry.Pose;
        carry.IntentLeft -= dt;
        if (carry.Player != null && carry.IntentLeft > 0 && carry.Intent != Vector2.Zero) {
            carry.IdleFor = 0;
            ClearRoute(carry);
            var step = carry.Intent * (dt * Pace);
            var next = new CarryPose(from.At + step, from.Angle);
            // Turn the load into the direction of travel when it has room. Side-stepping still works beside a wall.
            float turn = Mathf.AngleDifference(from.Angle, step.Angle());
            if (Mathf.Abs(turn) > Mathf.Pi / 2) turn -= Mathf.Sign(turn) * Mathf.Pi;
            var turned = next with { Angle = from.Angle + Mathf.Clamp(turn, -dt * 1.1f, dt * 1.1f) };
            if (carry.Clearance.Between(from, turned)) Place(carry, turned);
            else if (carry.Clearance.Between(from, next)) Place(carry, next);
            return (!carry.AlignAtDestination || carry.Station?.Kind == ThingKind.Sawmill) && AtDestination(carry);
        }
        carry.IdleFor += dt;
        if (carry.IdleFor < WorkerTakesOverAfter || carry.RouteBlocked) return false;
        if (carry.Mine != null && (carry.Fitting > 0 || carry.Route.Count > 0 && carry.Waypoint == carry.Route.Count))
            return FitSupport(carry, dt);
        if (carry.Route.Count == 0) {
            WalkSearch.Result result;
            if (carry.Search == null) {
                carry.Search = new HeavyCarryRoute(carry.Clearance, from, carry.Destination.At,
                    carry.AlignAtDestination ? carry.Destination.Angle : null, eitherEnd: carry.Station?.Kind == ThingKind.Sawmill);
                result = carry.Search.Begin(carry.Route);
            } else result = carry.Search.Continue(carry.Route, 16);
            if (result == WalkSearch.Result.Searching) return false;
            if (result == WalkSearch.Result.Blocked) {
                Tell(carry, "No clear route for the load and both carriers.");
                carry.RouteBlocked = true;
                return carry.Player == null;
            }
            carry.Search = null;
            if (carry.Route.Count == 0) return Arrived(carry, dt);
        }
        var waypoint = carry.Route[carry.Waypoint];
        float distance = HeavyCarryRoute.Travel(carry.Load, from, waypoint);
        float part = distance <= dt * Pace ? 1 : dt * Pace / distance;
        var stepTo = HeavyCarryRoute.Between(from, waypoint, part);
        if (!carry.Clearance.Between(from, stepTo)) { ClearRoute(carry); return false; }
        Place(carry, stepTo);
        if (part == 1) carry.Waypoint++;
        return carry.Waypoint == carry.Route.Count && Arrived(carry, dt);
    }

    private bool Arrived(Carry carry, float dt) => carry.Mine == null || FitSupport(carry, dt);

    private bool FitSupport(Carry carry, float dt) {
        carry.First!.Status = carry.Second.Status = "Fitting a steel support";
        carry.Fitting += dt;
        if (carry.Fitting < MineSteelSupports.FitSeconds) return false;
        world.Mines.Steel.Fit(carry.Mine!, carry.SupportDepth, carry.Thing);
        return true;
    }

    private static bool AtDestination(Carry carry) => carry.Thing.Pos.DistanceSquaredTo(carry.Destination.At) < .04f &&
        (!carry.AlignAtDestination || Mathf.Abs(Mathf.Sin(carry.Thing.Rotation - carry.Destination.Angle)) < .08f);

    private static void ClearRoute(Carry carry) {
        carry.Route.Clear(); carry.Waypoint = 0; carry.Search = null; carry.RouteBlocked = false;
    }

    private static void Place(Carry carry, CarryPose pose) {
        carry.Thing.Pos = pose.At;
        carry.Thing.Rotation = pose.Angle;
        var near = carry.Load.End(pose.At, pose.Angle, carry.PlayerAtFarEnd);
        if (carry.Player is PlayerState player) player.Pos = near;
        else carry.First!.Pos = near;
        carry.Second.Pos = carry.Load.End(pose.At, pose.Angle, !carry.PlayerAtFarEnd);
    }

    private void Finish(int index, bool delivered = false) {
        var carry = active[index];
        active.RemoveAt(index);
        if (carry.Mine != null) carry.Mine.MineFittingBeam = 0;
        carry.Thing.HeavyCarried = false;
        carry.Thing.HeavyOrderBy = 0;
        Reserve(carry.First, 0);
        Reserve(carry.Second, 0);
        if (carry.Player is PlayerState player) { player.HeavyCarryId = 0; player.Warp++; }
        if (delivered && carry.Station is { Kind: ThingKind.Sawmill } sawmill) world.Sawmill.Receive(sawmill, carry.Thing);
    }

    private void Status(Carry carry, string action) {
        var description = world.Phrase(action, world.Data.Name(carry.Thing.Kind));
        if (carry.First != null) carry.First.Status = description;
        carry.Second.Status = description;
    }

    private void Tell(Carry carry, string message) {
        using var acting = world.ActAs(carry.OrderedBy);
        world.Say(message);
    }

    internal void Reset() => active.Clear();
}
