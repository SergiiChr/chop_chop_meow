using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class RatSteps {
    public static World RatClearing(GameData data) {
        var world = EmptyWorld(data);
        world.QuietNights = true;
        return world;
    }

    /// <summary>Puts one occupied burrow beside the food, without waiting for a random valley burrow to appear there.</summary>
    public static RatBurrow BurrowNearSpawn(World world) => world.RatBurrows.Establish(Terrain.Spawn + new Vector2(0, 3.5f));

    public static void StartRatNight(World world) {
        float nightfall = (world.Day - 1 + world.Data.NightStarts) * world.Data.DaySeconds;
        if (nightfall <= world.Time) nightfall += world.Data.DaySeconds;
        SkipClock(world, nightfall - world.Time - .05f);
        world.Tick(.1f);
        Require(world.Night, "the rats' night should have started");
    }

    public static void WaitForRatMeal(World world, RatBurrow home) {
        SafeTick(world, 20, until: () => home.Rat?.Activity == RatActivity.Eating);
        Require(home.Rat is { Activity: RatActivity.Eating }, $"the rat should be eating, but was {home.Rat?.Activity} at {home.Rat?.Pos}");
    }

    public static void EndRatNight(World world) {
        SkipClock(world, world.Day * world.Data.DaySeconds - world.Time - .05f);
        world.Tick(.1f);
        Require(!world.Night, "the rats' night should have ended");
    }
}
