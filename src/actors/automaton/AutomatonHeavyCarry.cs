using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Reserves one Log or Steel beam for one Automaton until it reaches the set-down point or has to stop.</summary>
internal sealed class AutomatonHeavyCarry(World world) {
    private const float TurnSpeed = 1.1f, LiftSeconds = .4f;
    private readonly List<Order> orders = [];

    private sealed class Order(Thing actor, Thing load, PlayerState owner, AutomatonCarryRoute.Leg[] legs, bool flipped, AutomatonCarryRoute route) {
        internal readonly Thing Actor = actor, Load = load;
        internal readonly PlayerState Owner = owner;
        internal readonly AutomatonCarryRoute.Leg[] Legs = legs;
        internal readonly bool Flipped = flipped;
        internal readonly AutomatonCarryRoute Route = route;
        internal int Leg;
        internal float LiftedFor;
    }

    internal bool Start(Thing actor, Thing thing, Vector2 destination) {
        if (actor.Automaton is not { Engine.Installed: true, CarryLoad: 0, Move: null, Service: null, Excavation: null } state
            || world.Find(actor.Id) != actor || HeavyLoad.Of(thing.Kind) is not { } load || !Strength.Meets(load.Weight, [Automatons.Strength])
            || !HeavyLoad.Valid(thing) || world.Find(thing.Id) != thing || world.Busy()) return false;
        if (!world.Reaches(actor)) { world.Say("Move closer to the Automaton."); return false; }
        if (!Automatons.InOrderRange(thing.Pos, destination) || !destination.IsFinite() || destination.DistanceSquaredTo(thing.Pos) < .09f) {
            world.Say("Choose a different spot on dry ground near the load.");
            return false;
        }
        if (world.Forwarded(Verb.StartAutomatonCarry, actor.Id, other: thing.Id, at: destination)) return false;
        if (thing.HeavyOrderBy != 0) { world.Say("This load is already spoken for."); return false; }
        var clearance = new AutomatonCarryRoute(world, actor, load);
        if (clearance.Plan(thing, destination, out bool flipped) is not { } route) {
            world.Say("The Automaton needs a clear approach and room to turn and carry the whole load.");
            return false;
        }
        orders.Add(new(actor, thing, world.S.Actor, route, flipped, clearance));
        state.CarryLoad = thing.Id;
        thing.HeavyOrderBy = world.S.Actor.Id;
        return true;
    }

    internal Thing? CarrierOf(Thing load) {
        foreach (var actor in world.ThingsOf(ThingKind.Automaton))
            if (actor.Automaton?.CarryLoad == load.Id) return actor;
        return null;
    }

    internal void Rejoin(PlayerState player) {
        foreach (var order in orders)
            if (order.Owner == player) order.Load.HeavyOrderBy = player.Id;
    }

    internal void Stop(int load) {
        for (int i = 0; i < orders.Count; i++) {
            var order = orders[i];
            if (order.Load.Id != load || order.Owner != world.S.Actor) continue;
            Finish(i);
            return;
        }
    }

    internal void Tick(float dt) {
        if (!(dt > 0)) return;
        for (int i = orders.Count - 1; i >= 0; i--) {
            var order = orders[i];
            if (world.Find(order.Actor.Id) != order.Actor || world.Find(order.Load.Id) != order.Load || Advance(order, dt))
                Finish(i);
        }
    }

    private bool Advance(Order order, float dt) {
        var actor = order.Actor;
        var from = new CarryPose(actor.Pos, actor.Rotation);
        bool carrying = order.Load.HeavyCarried;
        var leg = order.Legs[order.Leg];
        if (leg.Loaded && !carrying) {
            if (!order.Route.Between(from, from, true)) return Halt(order, "The Automaton no longer has room to lift the load.");
            float powered = world.Automatons.RunActivity(actor, Math.Min(dt, LiftSeconds - order.LiftedFor));
            if (!(powered > 0)) return Halt(order, "The Automaton needs Coal and water to carry the load.");
            order.LiftedFor += powered;
            if (order.LiftedFor >= LiftSeconds) order.Load.HeavyCarried = true;
            return false;
        }

        var target = leg.Target;
        float angle = Mathf.AngleDifference(from.Angle, target.Angle);
        float distance = from.At.DistanceTo(target.At);
        float seconds = distance > 0 ? distance / Automatons.Speed : Math.Abs(angle) / TurnSpeed;
        if (seconds > .00001f) {
            float needed = Math.Min(dt, seconds);
            var next = HeavyCarryRoute.Between(from, target, needed / seconds);
            if (!order.Route.Between(from, next, carrying)) return Halt(order, "The Automaton stopped where the route was blocked.");
            float powered = world.Automatons.RunActivity(actor, needed);
            if (!(powered > 0)) return Halt(order, "The Automaton needs Coal and water to carry the load.");
            if (distance > 0) {
                if (world.Automatons.Travel(actor, next.At, powered, from.Angle) == AutomatonTravel.Blocked)
                    return Halt(order, "The Automaton stopped where the route was blocked.");
            } else actor.Rotation = from.Angle + angle * (powered / seconds);
            if (powered < seconds) {
                if (carrying) PlaceLoad(order);
                return false;
            }
        }
        actor.Pos = target.At;
        actor.Rotation = Mathf.Wrap(target.Angle, -Mathf.Pi, Mathf.Pi);
        if (carrying) PlaceLoad(order);
        order.Leg++;
        return order.Leg == order.Legs.Length;
    }

    private static void PlaceLoad(Order order) {
        var held = AutomatonCarryRoute.Held(new(order.Actor.Pos, order.Actor.Rotation), order.Flipped);
        order.Load.Pos = held.At;
        order.Load.Rotation = Mathf.Wrap(held.Angle, -Mathf.Pi, Mathf.Pi);
    }

    private bool Halt(Order order, string message) {
        using var acting = world.ActAs(order.Owner);
        world.Say(message);
        return true;
    }

    private void Finish(int index) {
        var order = orders[index];
        orders.RemoveAt(index);
        order.Load.HeavyOrderBy = 0;
        order.Load.HeavyCarried = false;
        order.Actor.Automaton!.CarryLoad = 0;
    }

    internal void Reset() => orders.Clear();
}
