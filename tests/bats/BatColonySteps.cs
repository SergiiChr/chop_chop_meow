using System.Linq;
using ChopChopMeow;
using static SetupSteps;

internal static class BatColonySteps {
    public static void FellValleyTrees(World world) {
        var habitat = BatHabitats.Regions[BatHabitats.Valley];
        foreach (var tree in world.ThingsOf(ThingKind.Tree).ToArray())
            if (habitat.Contains(tree.Pos)) Fell(world, tree);
    }

    // A whole stand of planted acorns would take far longer to plant and water than one check can run.
    public static void PlantYoungWood(World world) {
        for (int i = 0; i < 120; i++) {
            world.Add(ThingKind.Tree, Terrain.Point(80 + i / 10 * 3, -12 + i % 10 * 2), 0).TreeStage = 1;
            world.Add(ThingKind.Tree, Terrain.Point(-150 + i, 30), World.TreeWood);
        }
    }

    // Advances the planted stand to half-grown. Ordinary watering and growth are exercised by ReplantingChecks.
    public static void GrowWood(World world) {
        foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
            if (tree.TreeStage != 1) continue;
            tree.TreeStage = 6;
            tree.Remaining = World.TreeWood / 2;
        }
    }
}
