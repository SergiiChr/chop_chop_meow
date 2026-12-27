using ChopChopMeow;
using Godot;
using static SetupSteps;
using static WorldSteps;

internal static class PlayerTemperatureSteps {
    internal static readonly Vector2 CabinSite = new(154, 151);
    internal static readonly Vector2 CabinShadow = new(156.5f, 150.2f);
    internal static readonly Vector2 MovingCabinShadow = new(156.25f, 152);
    internal static readonly Vector2 MountainShadow = new(99.12093f, 129.98166f);
    internal static readonly Vector2 TreeSite = new(150, 147);
    internal static readonly Vector2 TreeShadow = new(153.5f, 145.4f);

    /// <summary>Skips the first season and the part of the day before this sample without relying on earlier exposure.</summary>
    internal static void SummerSunArc(World world, float arc) =>
        SkipClock(world, (30 + arc * world.Data.Sunset) * world.Data.DaySeconds - world.Time);

    internal static World BeforePeakSun(GameData data, Vector2 at) {
        var world = EmptyWorld(data);
        world.Player = at;
        SummerSunArc(world, .5f);
        SkipClock(world, -data.HourSeconds * 1.5f);
        return world;
    }

    internal static bool RestingOnGround(ActorRig rig, float floor) =>
        rig.Head.GlobalPosition.Y < floor + .32f && rig.Root.ToGlobal(rig.Fist(false)).Y < floor + .09f;

    /// <summary>Uses short fixture timings to exercise cold collapse while ordinary winter play has no collapse timing.</summary>
    internal static World WithDangerousCold(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CabinShadow;
        SetDangerousCold(world);
        return world;
    }

    internal static void SetDangerousCold(World world) {
        int winterDay = world.Day;
        while (SeasonCalendar.OnDay(winterDay) != Season.Winter) winterDay++;
        if (winterDay != world.Day) {
            var data = world.Data;
            SkipClock(world, (winterDay - 1) * data.DaySeconds + data.HourSeconds * 5 - world.Time);
        }
        world.TemperatureCollapse.ColdTiming = (.25, .5);
    }
}
