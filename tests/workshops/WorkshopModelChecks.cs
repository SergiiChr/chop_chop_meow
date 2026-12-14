using ChopChopMeow;
using static Checks;
using static WorldSteps;

/// <summary>The Workshop's structural model stays within the building budget with a full receiving shelf.</summary>
internal static class WorkshopModelChecks {
    internal static void Check(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        foreach (string item in new[] { "steel_sheet", "steel_parts", "planks", "iron_bar", "wood_parts" })
            WorkshopSteps.Deliver(world, workshop, item, 1);
        var prop = (WorkshopProp)WorldModels.Build(workshop);
        try {
            prop.Sync(workshop, world.Workshops, live: true);
            Require(ModelSteps.Triangles(prop.Root, visibleOnly: true) <= 2500, "the stocked Workshop should stay within the building triangle ceiling");
        } finally { prop.Root.Free(); }
    }
}
