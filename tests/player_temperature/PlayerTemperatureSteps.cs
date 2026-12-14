using ChopChopMeow;
using Godot;
using static SetupSteps;

internal static class PlayerTemperatureSteps {
    internal static readonly Vector2 CabinSite = new(154, 151);
    internal static readonly Vector2 CabinShadow = new(156.5f, 150.2f);
    internal static readonly Vector2 MountainShadow = new(111.12f, 136.36f);
    internal static readonly Vector2 TreeSite = new(150, 147);
    internal static readonly Vector2 TreeShadow = new(153.5f, 145.4f);

    /// <summary>Skips the first season and the part of the day before this sample without relying on earlier exposure.</summary>
    internal static void SummerSunArc(World world, float arc) =>
        SkipClock(world, (30 + arc * world.Data.Sunset) * world.Data.DaySeconds - world.Time);
}
