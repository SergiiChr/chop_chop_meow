using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>One assembly per Workshop, from staged inputs to a checked position outside the bay.</summary>
internal sealed class Workshops(World world) {
    internal const int ShelfSlots = 5;
    internal const float CheckoutSeconds = 3;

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
