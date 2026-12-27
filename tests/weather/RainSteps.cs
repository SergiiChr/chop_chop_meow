using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

internal static class RainSteps {
    // Known outcomes for the first day. Each fixture still exercises the world's normal daily roll.
    public const int DrySeed = 0, LightSeed = 19, HeavySeed = 17;

    /// <summary>Puts the clock in the first minute of a day's rain and returns when that rain ends.</summary>
    public static float StartRain(World world, Precipitation rain) {
        int seed = rain == Precipitation.Light ? LightSeed : HeavySeed;
        float step = world.Data.HourSeconds / 60;
        float from = -1;
        for (int minute = 0; minute < 24 * 60; minute++) {
            float at = minute * step;
            SetWeather(world, seed, at);
            if (world.Weather.Rain == rain) {
                if (from < 0) from = at;
            } else if (from >= 0) { SetWeather(world, seed, from); return at; }
        }
        throw new System.InvalidOperationException($"The fixture should find both edges of first-day {rain} rain.");
    }

    /// <summary>Stages a shower within the shared game's current day so saved history still matches the clock.</summary>
    public static void StartRainToday(World world, Precipitation rain) {
        int day = world.Day;
        float at = (day - 1) * world.Data.DaySeconds + .5f * world.Data.HourSeconds;
        for (int seed = 0; seed < 10_000; seed++) {
            SetWeather(world, seed, at);
            var (kind, start, end) = world.Weather.RainWindow(day);
            if (kind == rain && start <= at && end >= at + world.Data.HourSeconds) return;
        }
        throw new System.InvalidOperationException($"The fixture should find a window of {rain} rain on day {day}.");
    }

    /// <summary>Places a burning campfire in easy reach of the player.</summary>
    public static Thing BurningCampfire(World world) {
        world.Player = new Vector2(20, 19);
        var fire = world.Add(ThingKind.Campfire, new Vector2(20, 20));
        fire.Burn = world.Data.CampfireSeconds;
        Require(world.Reaches(fire), "the placed campfire should be within reach for feeding");
        return fire;
    }
}
