using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>One assembly per Workshop, from staged inputs to a checked position outside the bay.</summary>
internal sealed class Workshops(World world) {
    internal const int ShelfSlots = 5;
    internal const float CheckoutSeconds = 5.5f;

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
        if (!Owns(workshop) || workshop.WorkshopWork != null || !world.Data.WorkshopProjects.ContainsKey(project)) return false;
        workshop.WorkshopWork = new WorkshopWork { Project = project };
        return true;
    }

    internal bool Building(PlayerState player) {
        foreach (var workshop in world.ThingsOf(ThingKind.Workshop))
            if (workshop.WorkshopWork is { Builder: > 0 } work && work.Builder == player.Id) return true;
        return false;
    }

    private void LetGo(WorkshopWork work) {
        if (work.Builder > 0 && world.PlayerById(work.Builder) is { } player) player.Warp++;
        work.Builder = 0;
    }

    internal void Stop(Thing workshop, PlayerState player) {
        if (workshop.WorkshopWork is { } work && work.Builder == player.Id) LetGo(work);
    }

    internal void Stop(PlayerState player) {
        foreach (var workshop in world.ThingsOf(ThingKind.Workshop)) Stop(workshop, player);
    }

    /// <summary>Free a stopped builder's hands. Loading a save also releases the old peer id.</summary>
    internal void BeginTick() {
        foreach (var workshop in world.ThingsOf(ThingKind.Workshop)) {
            if (workshop.WorkshopWork is not { Builder: not 0 } work) continue;
            if (!work.Worked) LetGo(work);
            work.Worked = false;
        }
    }

    internal Vector2 BuilderStand(Thing workshop) =>
        workshop.ToWorld(workshop.WorkshopWork is { } work && Project(workshop) is { } project
            ? WorkshopRoute.At(work, project).Stand : WorkshopSite.WorkStand);

    internal bool AtWorkStand(Thing workshop, Vector2 position) =>
        position.DistanceSquaredTo(BuilderStand(workshop)) <= .25f * .25f;

    internal bool Work(Thing workshop, PlayerState player, float seconds) {
        if (player.Id <= 0 || world.PlayerById(player.Id) != player || player.Health <= 0 || player.RespawnIn > 0 || player.BoarHit.HasValue || player.Mauled || player.CaveFloor != null
            || player.TemperatureCollapsed || player.IceFall.HasValue
            || player.Sheltered != 0 || player.SleepingAt != 0 || player.BoatId != 0 || player.PierShed != 0 || player.HeavyCarryId != 0
            || !Advance(workshop, player.Id, player.Pos, seconds)) return false;
        player.Pos = BuilderStand(workshop);
        return true;
    }

    internal bool Work(Thing workshop, Worker worker, float seconds) {
        if (worker.Id <= 0 || !world.Workers.Contains(worker) || worker.Health <= 0 || worker.Assignment != workshop.Id
            || worker.HeavyCarryId != 0 || worker.Passage != Passage.None || !Advance(workshop, -worker.Id, worker.Pos, seconds)) return false;
        worker.Pos = BuilderStand(workshop);
        return true;
    }

    private bool Advance(Thing workshop, int builder, Vector2 position, float seconds) {
        if (!Owns(workshop) || workshop.WorkshopWork is not { } work || !float.IsFinite(seconds) || seconds <= 0 || !position.IsFinite()
            || work.Builder != 0 && work.Builder != builder || !AtWorkStand(workshop, position)) return false;
        if (!AdvanceStep(workshop, work, seconds)) {
            if (work.Builder == builder) LetGo(work);
            return false;
        }
        // Drop any walk the guest reported on the way to the bay.
        if (work.Builder == 0 && builder > 0) world.PlayerById(builder)!.Warp++;
        work.Builder = builder;
        work.Worked = true;
        return true;
    }

    private bool AdvanceStep(Thing workshop, WorkshopWork work, float seconds) {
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
        LetGo(workshop.WorkshopWork);
        workshop.WorkshopWork = null;
        return true;
    }

    internal bool ExitClear(Thing workshop) {
        if (!WorkshopSite.GroundFits(world, workshop.Pos, workshop.Rotation, WorkshopSite.Apron)) return false;
        foreach (var thing in world.Things) {
            if (thing == workshop || thing.CaveFloor != null || !thing.TakesGround || World.BuiltOver(thing.Kind) ||
                thing.IsResource && thing.Kind != ThingKind.Tree && thing.Remaining <= 0) continue;
            if (WorkshopSite.Overlaps(workshop.Pos, workshop.Rotation, thing)) return false;
        }
        return true;
    }

    /// <summary>Where the unfinished assembly sits, or where its center has reached during checkout.</summary>
    internal static Vector2 AssemblyOffset(WorkshopWork work, WorkshopProject project) =>
        work.Step < project.Steps.Length ? Vector2.Zero : Vector2.Down * WorkshopRoute.PushDistance(work.Progress);

    internal bool Valid(Thing thing) {
        if (thing.WorkshopWork is not { } work) return true;
        return thing.Kind == ThingKind.Workshop && work.Project is { Length: > 0 } && Project(thing) is { } project && work.Step >= 0 && work.Step <= project.Steps.Length
            && work.Progress is >= 0 and <= 1 && (work.Step == project.Steps.Length || work.Progress < 1)
            && (work.ComponentSlot == null || work.ComponentSlot is >= 0 and < ShelfSlots && work.Progress > 0
                && work.Step < project.Steps.Length && project.Steps[work.Step].Component != null);
    }

    private bool Owns(Thing workshop) => !world.Remote && workshop.Kind == ThingKind.Workshop && world.Find(workshop.Id) == workshop;
}
