using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Reserves a Workshop and parks the live Automaton at the work spot for timed service.</summary>
internal sealed class AutomatonService(World world) {
    internal const float Seconds = 4;

    internal Thing? At(Thing workshop) {
        foreach (var actor in world.ThingsOf(ThingKind.Automaton))
            if (actor.Automaton?.Service?.Workshop == workshop.Id) return actor;
        return null;
    }

    internal void Order(Thing actor, Thing workshop) {
        if (actor.Automaton is not { Service: null, CarryLoad: 0, Excavation: null, ActiveSeconds: > 0 } state || workshop.Kind != ThingKind.Workshop
            || world.Find(actor.Id) != actor || world.Find(workshop.Id) != workshop || !world.Reaches(actor) || world.Busy()
            || world.Forwarded(Verb.ParkAutomatonForService, actor.Id, other: workshop.Id)) return;
        if (workshop.WorkshopWork != null || At(workshop) != null) {
            world.Say("The Workshop bay is already in use.");
            return;
        }
        var apron = workshop.ToWorld(WorkshopSite.Checkout);
        var local = (actor.Pos - workshop.Pos).Rotated(-workshop.Rotation);
        bool inLane = MathF.Abs(local.X) <= .05f && local.Y is >= 0 and <= WorkshopSite.CheckoutDepth;
        bool clear = inLane ? world.Automatons.ClearLeg(actor, actor.Pos, workshop.Pos)
            : Automatons.InOrderRange(actor.Pos, apron) && world.Automatons.ClearLeg(actor, actor.Pos, apron)
                && world.Automatons.ClearLeg(actor, apron, workshop.Pos);
        if (!clear) { world.Say("Move the Automaton near the Workshop’s clear front apron."); return; }
        state.Move = null;
        state.Service = new() { Workshop = workshop.Id, Parking = inLane ? AutomatonParking.Bay : AutomatonParking.Apron };
    }

    internal void Park(Thing actor, AutomatonServiceOrder order, float dt) {
        if (world.Find(order.Workshop) is Thing workshop) {
            if (order.Parking == AutomatonParking.Parked) return;
            bool atApron = order.Parking == AutomatonParking.Apron;
            var target = atApron ? workshop.ToWorld(WorkshopSite.Checkout) : workshop.Pos;
            switch (world.Automatons.Travel(actor, target, dt)) {
                case AutomatonTravel.Moving: return;
                case AutomatonTravel.Arrived:
                    actor.Pos = target;
                    order.Parking = atApron ? AutomatonParking.Bay : AutomatonParking.Parked;
                    if (!atApron) actor.Rotation = workshop.Rotation;
                    return;
            }
        }
        actor.Automaton!.Service = null;
        world.SayToAll("The Automaton stopped before reaching the Workshop bay.");
    }

    internal bool Advance(Thing workshop, Thing actor, float dt, int operatorId) {
        if (actor.Automaton is not { Service: { Parking: AutomatonParking.Parked } order } state || order.Workshop != workshop.Id) return false;
        workshop.WorkshopOperator = operatorId;
        order.Progress += dt / Seconds;
        if (order.Progress < 1) return true;
        state.ActiveSeconds = 0;
        state.Service = null;
        workshop.Rounds++;
        world.SayToAll("The Automaton’s condition is restored. Move it out when ready.");
        return true;
    }

    internal static bool Valid(SaveState save) {
        foreach (var actor in save.Things.Of(ThingKind.Automaton)) {
            if (actor.Automaton?.Service is not { } order) continue;
            var workshop = save.Things.Find(order.Workshop);
            if (workshop?.Kind != ThingKind.Workshop || workshop.WorkshopWork != null || order.Parking == AutomatonParking.Parked && actor.Pos != workshop.Pos) return false;
            foreach (var other in save.Things.Of(ThingKind.Automaton))
                if (other.Id < actor.Id && other.Automaton?.Service?.Workshop == order.Workshop) return false;
        }
        return true;
    }
}
