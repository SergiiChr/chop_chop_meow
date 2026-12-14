using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>One assembly per Workshop, from staged inputs to a checked position outside the bay.</summary>
internal sealed class Workshops(World world) {
    internal const int ShelfSlots = 5;
    internal const float CheckoutSeconds = 3;

    private const float StandReach = .32f;
    private readonly Dictionary<int, PlayerWork> players = new();
    private readonly record struct PlayerWork(PlayerState Player, string Project, int Step, int ServiceActor = 0, bool Started = false);

    internal bool Known(string project) => world.Data.WorkshopProjects.GetValueOrDefault(project)?.Schematic is string book
        && world.Schematics.HasRead(book);

    internal static Vector2 Stand(Thing workshop, string project) =>
        workshop.ToWorld(project == Automatons.Project ? new Vector2(-1.18f, .2f) : WorkshopSite.WorkStand);

    internal bool AtStand(Thing workshop, string project) => world.Near(workshop, StandReach, Stand(workshop, project)) && !world.Occupied;

    internal bool BayOccupied(Thing workshop) {
        if (world.AutomatonService.At(workshop) != null) return true;
        foreach (var actor in world.ThingsOf(ThingKind.Automaton))
            if (WorkshopSite.UsesFloor(workshop, actor.Pos, Automatons.Clearance)) return true;
        return false;
    }

    internal void StartOrder(Thing workshop, string project) {
        if (workshop.Kind != ThingKind.Workshop || !Known(project) || !world.Reaches(workshop) || world.Busy()
            || world.Forwarded(Verb.StartWorkshopOrder, workshop.Id, item: project)) return;
        Start(workshop, project);
    }

    internal void Operate(Thing workshop, string project, int step) {
        if (workshop.Kind != ThingKind.Workshop || !Known(project) || workshop.WorkshopWork is not { } work
            || work.Project != project || work.Step != step || !AtStand(workshop, project) || world.Busy()
            || world.Forwarded(Verb.OperateWorkshop, workshop.Id, item: project, count: step)) return;
        if (Blocked(workshop, project) is string reason) { world.Say(reason); return; }
        if (players.ContainsKey(workshop.Id) || world.PlayerById(world.ActorId) is not PlayerState player) return;
        players.Add(workshop.Id, new(player, project, step));
    }

    internal void OperateService(Thing workshop, int actorId) {
        if (workshop.Kind != ThingKind.Workshop || !AtStand(workshop, Automatons.Project) || world.Busy()
            || world.Forwarded(Verb.ServiceAutomaton, workshop.Id, other: actorId)) return;
        if (ServiceActor(workshop, actorId) == null || players.ContainsKey(workshop.Id) || world.PlayerById(world.ActorId) is not PlayerState player) return;
        players.Add(workshop.Id, new(player, Automatons.Project, 0, ServiceActor: actorId));
    }

    private Thing? ServiceActor(Thing workshop, int actorId) =>
        world.Find(actorId) is { Automaton.Service: { Parking: AutomatonParking.Parked } service } actor
            && service.Workshop == workshop.Id ? actor : null;

    internal string? Blocked(Thing workshop, string project) {
        if (workshop.WorkshopWork is not { } work || work.Project != project) return "Waiting for a Workshop order";
        if (Step(workshop) is { } step) {
            if (work.Progress > 0) return null;
            foreach (var (item, count) in step.Materials)
                if (workshop.Inventory.Free(item) < count) return "Waiting for components on the receiving shelf";
            return null;
        }
        if (project == SteamEngines.Item) {
            var exit = workshop.ToWorld(WorkshopSite.Checkout);
            foreach (var item in world.ThingsOf(ThingKind.SteamEngine))
                if (item.Pos.DistanceSquaredTo(exit) < .25f) return "Pick up the Steam engine at the exit";
        }
        return ExitClear(workshop) ? null : "Clear the Workshop’s exit";
    }

    internal void ResetOperators() => players.Clear();

    internal void BeginTick(float dt) {
        foreach (var workshop in world.ThingsOf(ThingKind.Workshop)) workshop.WorkshopOperator = 0;
        foreach (var (id, order) in players) {
            if (world.Find(id) is not Thing workshop || world.PlayerById(order.Player.Id) != order.Player) { players.Remove(id); continue; }
            using var acting = world.ActAs(order.Player);
            if (!AtStand(workshop, order.Project) || order.Started && order.Player.Busy) { players.Remove(id); continue; }
            if (!order.Started) players[id] = order with { Started = true };
            if (order.ServiceActor != 0) {
                var actor = ServiceActor(workshop, order.ServiceActor);
                if (actor != null) world.AutomatonService.Advance(workshop, actor, dt, order.Player.Id);
                if (actor?.Automaton?.Service == null) players.Remove(id);
            } else {
                if (workshop.WorkshopWork?.Step != order.Step || Blocked(workshop, order.Project) != null) { players.Remove(id); continue; }
                Advance(workshop, dt, order.Player.Id);
                if (workshop.WorkshopWork?.Step != order.Step) players.Remove(id);
            }
        }
    }

    internal bool Work(Worker worker, Thing workshop, string project, float dt) {
        if (!Known(project) || worker.Tier != WorkerTier.Skilled) return false;
        if (!OperatorFree(worker, workshop)) return false;
        if (Blocked(workshop, project) is string reason) { worker.Status = reason; return false; }
        if (!WalkToStand(worker, workshop, project, dt)) return true;
        worker.Status = project == Automatons.Project ? "Assembling an Automaton" : "Assembling a Steam engine";
        return Advance(workshop, dt * worker.WorkRate, -worker.Id);
    }

    internal bool WorkService(Worker worker, Thing workshop, float dt) {
        if (worker.Tier != WorkerTier.Skilled || !OperatorFree(worker, workshop)) return false;
        if (world.AutomatonService.At(workshop) is not { Automaton.Service.Parking: AutomatonParking.Parked } actor) {
            worker.Status = "Waiting for an Automaton in the Workshop bay";
            return false;
        }
        if (!WalkToStand(worker, workshop, Automatons.Project, dt)) return true;
        worker.Status = "Servicing the Automaton";
        return world.AutomatonService.Advance(workshop, actor, dt * worker.WorkRate, -worker.Id);
    }

    private bool OperatorFree(Worker worker, Thing workshop) {
        if (!players.ContainsKey(workshop.Id) && workshop.WorkshopOperator == 0) return true;
        worker.Status = "Waiting for the Workshop operator";
        return false;
    }

    private bool WalkToStand(Worker worker, Thing workshop, string project, float dt) {
        if (!world.HandsFree(worker, dt)) return false;
        worker.Status = "Going to the Workshop bay";
        return world.Walk(worker, Stand(workshop, project), dt, StandReach / 2, exact: true);
    }

    private bool Advance(Thing workshop, float seconds, int actor) {
        var work = workshop.WorkshopWork!;
        int step = work.Step;
        if (work.Progress < 1 && !Work(workshop, seconds)) return false;
        workshop.WorkshopOperator = actor;
        if (work.Progress == 1) ReleaseOrder(workshop, work.Project);
        if (work.Step != step || workshop.WorkshopWork == null) workshop.Rounds++;
        return true;
    }

    private void ReleaseOrder(Thing workshop, string project) =>
        Release(workshop, at => project == Automatons.Project ? world.Automatons.Release(workshop, at) : ReleaseSteamEngine(workshop, at));

    private bool ReleaseSteamEngine(Thing workshop, Vector2 at) {
        world.Add(ThingKind.SteamEngine, at, 1, workshop.Rotation);
        world.Got(SteamEngines.Item);
        world.SayToAll("A Steam engine is ready outside the Workshop.");
        return true;
    }

    internal WorkshopProject? Project(Thing workshop) =>
        workshop.WorkshopWork?.Project is { Length: > 0 } id ? world.Data.WorkshopProjects.GetValueOrDefault(id) : null;

    internal WorkshopStep? Step(Thing workshop) =>
        workshop.WorkshopWork is { Step: >= 0 } work && Project(workshop) is { } project && work.Step < project.Steps.Length
            ? project.Steps[work.Step] : null;

    internal int IntakeRoom(Thing workshop, string item) =>
        workshop.WorkshopWork is { Progress: 0 } && Step(workshop) is { } step && step.Materials.TryGetValue(item, out int count)
            ? Math.Clamp(count - workshop.Inventory[item], 0, workshop.Inventory.Room(item)) : 0;

    /// <summary>Reserves an empty bay on the host for a product whose own job has authorized the assembly.</summary>
    internal bool Start(Thing workshop, string project) {
        if (!Owns(workshop) || workshop.WorkshopWork != null || BayOccupied(workshop) || !world.Data.WorkshopProjects.ContainsKey(project)) return false;
        workshop.WorkshopWork = new WorkshopWork { Project = project };
        return true;
    }

    /// <summary>Applies time from the product's active operator. Each started step spends its inputs once, including across a save.</summary>
    internal bool Work(Thing workshop, float seconds) {
        if (!Owns(workshop) || workshop.WorkshopWork is not { } work || !float.IsFinite(seconds) || seconds <= 0) return false;
        if (Step(workshop) is not { } step) {
            if (work.Progress >= 1 || !ExitClear(workshop)) return false;
            work.Progress = Math.Min(1, work.Progress + seconds / CheckoutSeconds);
            return true;
        }
        float progress = work.Progress + seconds / step.Seconds;
        if (progress <= work.Progress) return false;
        if (work.Progress == 0) {
            int? slot = null;
            if (step.Component is string item) {
                var slots = workshop.Inventory.Layout;
                for (int i = slots.Count - 1; i >= 0; i--)
                    if (slots[i].Item == item && slots[i].Count > slots[i].Held) { slot = i; break; }
            }
            if (!workshop.Inventory.Spend(step.Materials)) return false;
            work.ComponentSlot = slot;
        }
        if (progress < 1) work.Progress = progress;
        else { work.Step++; work.Progress = 0; work.ComponentSlot = null; }
        return true;
    }

    /// <summary>
    /// Gives the completed assembly to its product at the checkout point. The handoff returns true only after accepting it.
    /// A refusal leaves the assembly in the bay's care for another attempt.
    /// </summary>
    internal bool Release(Thing workshop, Func<Vector2, bool> handoff) {
        if (!Owns(workshop) || workshop.WorkshopWork is not { Progress: 1 } || Step(workshop) != null || !ExitClear(workshop)
            || !handoff(workshop.ToWorld(WorkshopSite.Checkout))) return false;
        workshop.WorkshopWork = null;
        return true;
    }

    internal bool ExitClear(Thing workshop) {
        if (!WorkshopSite.GroundFits(world, workshop.Pos, workshop.Rotation, WorkshopSite.Apron)) return false;
        foreach (var thing in world.Things) {
            if (thing == workshop || thing.CaveFloor != null || !thing.TakesGround || World.BuiltOver(thing.Kind) ||
                thing.IsResource && thing.Kind != ThingKind.Tree && thing.Remaining <= 0) continue;
            if (WorkshopSite.Overlaps(workshop.Pos, workshop.Rotation, thing.Kind, thing.Pos, thing.Rotation, thing.IsResource)) return false;
        }
        return true;
    }

    /// <summary>Where the unfinished assembly sits, or where its center has reached during checkout.</summary>
    internal static Vector2 AssemblyOffset(WorkshopWork work, WorkshopProject project) =>
        work.Step < project.Steps.Length ? Vector2.Zero : WorkshopSite.Checkout * work.Progress;

    internal bool Valid(Thing thing) {
        if (thing.WorkshopWork is not { } work) return true;
        return thing.Kind == ThingKind.Workshop && work.Project is { Length: > 0 } && Project(thing) is { } project && work.Step >= 0 && work.Step <= project.Steps.Length
            && work.Progress is >= 0 and <= 1 && (work.Step == project.Steps.Length || work.Progress < 1)
            && (work.ComponentSlot == null || work.ComponentSlot is >= 0 and < ShelfSlots && work.Progress > 0
                && work.Step < project.Steps.Length && project.Steps[work.Step].Component != null);
    }

    private bool Owns(Thing workshop) => !world.Remote && workshop.Kind == ThingKind.Workshop && world.Find(workshop.Id) == workshop;
}
