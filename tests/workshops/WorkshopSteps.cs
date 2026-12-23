using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

internal static class WorkshopSteps {
    internal const string Project = "workshop_check";

    internal static IDisposable RegisterReviewProject(GameData data, WorkshopProject? project = null) {
        data.WorkshopProjects.Add(Project, project ?? new WorkshopProject("Assembly check", "steel_parts", [
            new("Frame", 2, new() { ["steel_parts"] = 2 }, "steel_parts", new(-1.53f, .34f, .2f)),
            new("Cover", 2, new() { ["steel_sheet"] = 1 }, "steel_sheet", new(-1.53f, .34f, .2f))
        ], new(0, 1, -2.4f)));
        return new Registration(data);
    }

    internal static Thing BuildWorkshop(World world) {
        world.Player = new Vector2(26, 31);
        Give(world, "wood", 32);
        Give(world, "stone", 24);
        var workshop = world.Construction.Build(ThingKind.Workshop, new Vector2(26, 26));
        Require(workshop != null, "the Workshop and its exit should fit the clearing");
        return workshop;
    }

    internal static void Deliver(World world, Thing workshop, string item, int count) {
        Give(world, item, count);
        Require(world.Transfer(world.Backpack, workshop.Inventory, item, count) == count, "the player should move parts to the receiving shelf");
    }

    private sealed class Registration(GameData data) : IDisposable {
        public void Dispose() => data.WorkshopProjects.Remove(Project);
    }
}
