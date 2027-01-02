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

    private sealed class Carry(Thing thing, CarryClearance clearance, PlayerState orderedBy, PlayerState? player, Worker? first, Worker second, bool playerAtFarEnd, Vector2 destination, Thing? station, Thing? mine = null, int supportDepth = 0, float? alignedAngle = null, Thing? supplyMine = null) {
        internal readonly Thing Thing = thing;
        internal readonly CarryClearance Clearance = clearance;
        internal HeavyLoad Load => Clearance.Load;
        internal readonly PlayerState OrderedBy = orderedBy;
        internal readonly PlayerState? Player = player;
        internal readonly Worker? First = first;
        internal readonly Worker Second = second;
        internal readonly bool PlayerAtFarEnd = playerAtFarEnd;
        internal readonly Vector2 Destination = destination;
        internal readonly Thing? Station = station;
        internal float? DeliveryAngle => alignedAngle ?? (Station == null ? null : SawingStation.LogAngle(Station.Rotation));
        internal readonly Thing? Mine = mine;
        internal readonly Thing? SupplyMine = supplyMine;
        internal readonly int SupportDepth = supportDepth;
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
    private bool CanJoin(Worker w, Thing? mine = null) => w.Health > 0 && w.HeavyCarryId == 0 && !world.Rescue.IsRescuing(w) && w.SurfaceCrossing.Crossing == null && StillAvailable(w, mine);

    private bool StillAvailable(Worker w, Thing? mine) => w.Shove == null && !world.TreeFalls.Escape.Threatens(w) && world.OnDuty(w) && w.Passage == Passage.None &&
        w.Errand == PriceErrand.None && w.WageDebt <= 0 && w.Bag.Count == 0 && w.WaterAction == WorkerWaterAction.None &&
        w.FishingTrip == null && w.WorkState != WorkerWorkState.Boatbuilding && (world.Mines.PassageAt(w.Pos) is not MinePassage passage || mine != null && passage.Cliff == Cliff.Nearest(mine.Pos));

    /// <summary>Orders the nearest available workers to carry a load. With the player at one end, only one worker is called.</summary>
    public bool Start(Thing thing, Vector2 destination, bool withPlayer, Thing? target = null) {
        if (HeavyLoad.Of(thing.Kind) is not HeavyLoad load || !destination.IsFinite() || world.Find(thing.Id) != thing) return false;
        if (target != null && world.Find(target.Id) != target) return false;
        var station = target?.Kind == ThingKind.SawingStation ? target : null;
        var supplyMine = target?.Kind == ThingKind.Mine ? target : null;
        if (target != null && station == null && supplyMine == null) return false;
        float? alignedAngle = null;
        if (station != null) {
            if (thing.Kind != ThingKind.Log) return false;
            destination = SawingStation.Drop(station);
        }
        if (world.Busy() || world.Forwarded(Verb.StartHeavyCarry, thing.Id, other: target?.Id ?? 0, count: withPlayer ? 1 : 0, at: destination)) return false;
        if (station != null && (!world.SawingStation.DeliveryReady(station) || active.Exists(c => c.Station == station))) {
            world.Say("The Sawing station already has a Log coming or on the frame."); return false;
        }
        if (!world.Reaches(thing)) { world.Say("Walk closer to the load first."); return false; }
        if (supplyMine != null) {
            if (thing.Kind != ThingKind.SteelBeam || !world.Schematics.MetalworkingRevealed || !MineSteelSupports.CanSupply(supplyMine)) return false;
            if (world.Mines.Steel.Supplied(supplyMine) > 0 || active.Exists(c => c.SupplyMine == supplyMine)) {
                world.Say("Mine Supply already has a Steel beam or a delivery on the way."); return false;
            }
        }
        if (supplyMine == null && (!world.CanStandDry(destination) || world.WaterDepth(destination) > .04f || station == null && destination.DistanceSquaredTo(thing.Pos) < .09f)) {
            world.Say("Choose a different spot on open, dry ground."); return false;
        }
        if (thing.HeavyOrderBy != 0) { world.Say("This load is already spoken for."); return false; }
        if (withPlayer && (Barrel.In(world.S.Actor.Backpack) != null || world.S.Actor.CaveFloor != null)) {
            world.Say("You need both hands free on the surface."); return false;
        }
        var clearance = new CarryClearance(world, load);
        if (station != null && !clearance.Fits(new(destination, SawingStation.LogAngle(station.Rotation)))) {
            world.Say("Leave room for both carriers at the Sawing station."); return false;
        }
        if (!clearance.Fits(new(thing.Pos, thing.Rotation))) { world.Say("There is not enough room at both ends to lift this load."); return false; }
        if (supplyMine != null) {
            if (MineSteelSupports.SupplyPose(supplyMine, thing, clearance) is not CarryPose supply) {
                world.Say("Clear a route for the Steel beam and both carriers at mine Supply."); return false;
            }
            (destination, alignedAngle) = (supply.At, supply.Angle);
        }
        var player = withPlayer ? world.S.Actor : null;
        var near = load.End(thing.Pos, thing.Rotation, false);
        var far = load.End(thing.Pos, thing.Rotation, true);
        bool playerAtFarEnd = player != null && player.Pos.DistanceSquaredTo(far) < player.Pos.DistanceSquaredTo(near);
        if (playerAtFarEnd) (near, far) = (far, near);
        var first = player == null ? Nearest(near, mine: supplyMine) : null;
        var second = Nearest(far, first, supplyMine);
        if (second == null || player == null && first == null) { world.Say(withPlayer ? "An available worker is needed at the other end." : "Two available workers are needed."); return false; }
        if (!Strength.Meets(load.Weight, [player?.Strength ?? first!.Strength, second.Strength])) {
            world.Say("The carriers need more Strength."); return false;
        }
        var carry = new Carry(thing, clearance, world.S.Actor, player, first, second, playerAtFarEnd, destination, station, alignedAngle: alignedAngle, supplyMine: supplyMine);
        if (player != null && !ApproachPlayer(carry, player, near)) return false;
        Reserve(carry);
        if (supplyMine != null) world.Say("The crew will deliver the Steel beam to the mine’s Supply.");
        return true;
    }

    internal bool StartMineSupport(Thing beam, Worker? miner, Thing mine, int depth, CarryPose destination) {
        if (beam.HeavyOrderBy != 0 || mine.MineFittingBeam != 0 || miner != null && !CanJoin(miner, mine)) return false;
        var player = miner == null ? world.S.Actor : null;
        var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
        var near = load.End(beam.Pos, beam.Rotation, false);
        var far = load.End(beam.Pos, beam.Rotation, true);
        var actorPos = miner?.Pos ?? player!.Pos;
        bool actorAtFar = actorPos.DistanceSquaredTo(far) < actorPos.DistanceSquaredTo(near);
        var helper = Nearest(actorAtFar ? near : far, miner, mine);
        if (helper == null || !Strength.Meets(load.Weight, [miner?.Strength ?? player!.Strength, helper.Strength])) {
            if (player != null) world.Say("An available worker is needed at the other end.");
            return false;
        }
        var clearance = new CarryClearance(world, load);
        if (!clearance.Fits(new(beam.Pos, beam.Rotation)) || !clearance.Fits(destination)) {
            if (miner != null) miner.Status = World.BlockedPath;
            else world.Say("Clear a path for the Steel beam and both carriers.");
            return false;
        }
        var carry = new Carry(beam, clearance, world.S.Actor, player, miner, helper, actorAtFar, destination.At, null, mine, depth, destination.Angle);
        if (player != null && !ApproachPlayer(carry, player, actorAtFar ? far : near)) return false;
        mine.MineFittingBeam = beam.Id;
        Reserve(carry);
        return true;
    }

    private bool ApproachPlayer(Carry carry, PlayerState player, Vector2 end) {
        var result = approach.Begin(player.Pos, end, carry.PlayerWalk, exact: true, LedgeRule.HandsFull, wholeWalk: true);
        if (result == WalkSearch.Result.Searching) result = approach.Continue(carry.PlayerWalk, 4096);
        if (result != WalkSearch.Result.Found) { world.Say("There is no open walk to this end of the load."); return false; }
        world.ResetGather();
        world.Release();
        GroundHoles.Clear(player);
        BucketPouring.Clear(player);
        player.Swing = null;
        player.HeavyCarryId = carry.Thing.Id;
        player.Sprinting = false;
        player.Warp++;
        return true;
    }

    private void Reserve(Carry carry) {
        Reserve(carry.First, carry.Thing.Id);
        Reserve(carry.Second, carry.Thing.Id);
        carry.Thing.HeavyOrderBy = carry.OrderedBy.Id;
        active.Add(carry);
    }

    private Worker? Nearest(Vector2 end, Worker? except = null, Thing? mine = null) {
        Worker? found = null;
        float distance = float.PositiveInfinity;
        foreach (var worker in world.Workers) {
            if (worker == except || !CanJoin(worker, mine)) continue;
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
        player.CarryDirection = direction;
        if (!world.Remote) Intent(player, player.HeavyCarryId, direction);
    }

    internal void Intent(PlayerState player, int id, Vector2 direction) {
        if (id == 0 || player.HeavyCarryId != id || !direction.IsFinite()) return;
        foreach (var carry in active) {
            if (carry.Player != player || carry.Thing.Id != id) continue;
            carry.Intent = direction.LimitLength();
            carry.IntentLeft = IntentTimeout;
            return;
        }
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
        (carry.SupplyMine == null || world.Find(carry.SupplyMine.Id) == carry.SupplyMine) &&
        Valid(carry.Second, carry.Mine ?? carry.SupplyMine) && (carry.First == null || Valid(carry.First, carry.Mine ?? carry.SupplyMine)) &&
        (carry.Mine == null || world.Find(carry.Mine.Id) == carry.Mine && MineSteelSupports.CanFit(carry.Mine, carry.SupportDepth)
            && (carry.First == null || World.HasDuty(carry.First, carry.Mine.Id, JobKind.Mine))) &&
        (carry.Player == null || (carry.Player.Health > 0 && !carry.Player.Shove.HasValue && carry.Player.RespawnIn <= 0 && !carry.Player.Mauled && carry.Player.CaveFloor == null));

    private bool Valid(Worker worker, Thing? mine) => world.Workers.Contains(worker) && worker.Health > 0 && StillAvailable(worker, mine);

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
        if (carry.Mine != null && (carry.Thing.Progress > 0 || carry.Route.Count > 0 && carry.Waypoint == carry.Route.Count))
            return FitSupport(carry, dt);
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
            return AtDestination(carry) && Arrived(carry, dt);
        }
        carry.IdleFor += dt;
        if (carry.IdleFor < WorkerTakesOverAfter || carry.RouteBlocked) return false;
        if (carry.Route.Count == 0) {
            WalkSearch.Result result;
            if (carry.Search == null) {
                carry.Search = new HeavyCarryRoute(carry.Clearance, from, carry.Destination, carry.DeliveryAngle);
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
        carry.Second.Status = "Fitting a steel support";
        if (carry.First != null) carry.First.Status = carry.Second.Status;
        var mine = carry.Mine!;
        var beam = carry.Thing;
        var before = new SteelSupportFitting(new(mine), carry.SupportDepth, beam.Progress);
        beam.Progress += dt;
        var fitting = before with { Seconds = beam.Progress };
        int firstSide = carry.PlayerAtFarEnd == (Vector2.FromAngle(beam.Rotation).Dot(fitting.Passage.Inward) > 0) ? 1 : -1;
        PlaceCarriers(carry, fitting.Stand(firstSide), fitting.Stand(-firstSide));
        for (int side = -1; side <= 1; side += 2)
            if (before.Strikes(side) < fitting.Strikes(side)) world.Play("anvil_work", fitting.Post(side));
        if (beam.Progress < MineSteelSupports.FitSeconds) return false;
        world.Mines.Steel.Fit(mine, carry.SupportDepth, beam);
        return true;
    }

    private static bool AtDestination(Carry carry) => carry.Thing.Pos.DistanceSquaredTo(carry.Destination) < .04f &&
        (carry.DeliveryAngle is not float angle || Mathf.Abs(Mathf.Sin(carry.Thing.Rotation - angle)) < .08f);

    private static void ClearRoute(Carry carry) {
        carry.Route.Clear(); carry.Waypoint = 0; carry.Search = null; carry.RouteBlocked = false;
    }

    private static void Place(Carry carry, CarryPose pose) {
        carry.Thing.Pos = pose.At;
        carry.Thing.Rotation = pose.Angle;
        PlaceCarriers(carry, carry.Load.End(pose.At, pose.Angle, carry.PlayerAtFarEnd),
            carry.Load.End(pose.At, pose.Angle, !carry.PlayerAtFarEnd));
    }

    private static void PlaceCarriers(Carry carry, Vector2 first, Vector2 second) {
        if (carry.Player is PlayerState player) player.Pos = first;
        else carry.First!.Pos = first;
        carry.Second.Pos = second;
    }

    private void Finish(int index, bool delivered = false) {
        var carry = active[index];
        active.RemoveAt(index);
        if (carry.Mine != null) {
            carry.Mine.MineFittingBeam = 0;
            carry.Thing.Progress = 0;
        }
        carry.Thing.HeavyCarried = false;
        carry.Thing.HeavyOrderBy = 0;
        Reserve(carry.First, 0);
        Reserve(carry.Second, 0);
        if (carry.Player is PlayerState player) { player.HeavyCarryId = 0; player.Warp++; }
        if (delivered && carry.Station != null) world.SawingStation.Receive(carry.Station, carry.Thing);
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

    /// <summary>Sets down beams whose carriers or load are in the section that just closed.</summary>
    internal void MineCollapsed(MinePassage before, MinePassage after) {
        bool Covered(Vector2 at) => before.Contains(at) && !after.Contains(at);
        for (int i = active.Count - 1; i >= 0; i--) {
            var carry = active[i];
            if (carry.Thing.Kind != ThingKind.SteelBeam) continue;
            if (Covered(carry.Thing.Pos) || Covered(carry.Second.Pos)
                || Covered(carry.Player?.Pos ?? carry.First!.Pos)) Finish(i);
        }
    }

    internal void Reset() => active.Clear();
}
