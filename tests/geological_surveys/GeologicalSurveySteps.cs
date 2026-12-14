using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

internal static class GeologicalSurveySteps {
    internal static GeologicalSurveyOrder OrderGeologicalSurvey(World world) {
        var cliff = GeologicalSurveyReview.InlandIronCliff;
        world.Player = cliff.MineSpot + cliff.Face * 5;
        world.Look();
        Give(world, Inventory.Coins, GeologicalSurveyReview.SamplePrice * 2);
        Require(world.GeologicalSurveys.Order(world.Player, GeologicalSurveyReview.SamplePrice)
            && world.GeologicalSurveys.Pending != null, "the explored Valley zone should have a paid pending geological survey");
        world.Player = Terrain.Spawn;
        return world.GeologicalSurveys.Pending!.Value;
    }

    /// <summary>Starts a wolf on patrol near the tent instead of waiting for its den to send one there.</summary>
    internal static void WolfApproachesTheTent(World world, float distance) {
        var at = world.GeologicalSurveys.Visit.Geologist!.Pos + Vector2.Right * distance;
        PlaceWolf(world, new Wolf { Pos = at, Heading = Mathf.Pi }).Target = 0;
    }
}
