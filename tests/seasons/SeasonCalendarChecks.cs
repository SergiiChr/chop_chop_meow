using System.Collections.Generic;
using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>What the settlement clock says before and after a change of season and after loading.</summary>
public static class SeasonCalendarChecks {
    public static void Run(GameData data) {
        Test(CheckNewSettlementsStartInSpring, data);
        Test(CheckSeasonsChangeAtDawnEveryThirtyDays, data);
        Test(CheckTheCalendarSurvivesSavingAndLoading, data);
    }

    private static void CheckNewSettlementsStartInSpring(GameData data) {
        var world = new World(data);
        Require(world is { Day: 1, Season: Season.Spring, DayInSeason: 1 }, "a new settlement should start on the first day of spring");
        SkipClock(world, 90 * data.DaySeconds);
        Require(world.Season == Season.Winter, "the settlement should be in winter before starting over");
        world.NewGame();
        Require(world is { Day: 1, Season: Season.Spring, DayInSeason: 1 }, "starting over in winter should return to the first day of spring");
    }

    private static void CheckSeasonsChangeAtDawnEveryThirtyDays(GameData data) {
        var world = EmptyWorld(data);
        var announced = new List<(Season Season, int Day, int DayInSeason)>();
        world.SeasonChanged += season => announced.Add((season, world.Day, world.DayInSeason));
        foreach (var (lastDay, ending, starting) in new[] {
            (30, Season.Spring, Season.Summer), (60, Season.Summer, Season.Autumn),
            (90, Season.Autumn, Season.Winter), (120, Season.Winter, Season.Spring)
        }) {
            float dawn = lastDay * data.DaySeconds;
            SkipClock(world, dawn - world.Time - 1);
            world.Tick(.5f, sleeping: true);
            Require(world.Day == lastDay && world.Season == ending && world.DayInSeason == 30,
                $"the night of day {lastDay} should still be the last day of {ending}");
            RunUntilDawn(world);
            Require(world.Day == lastDay + 1 && world.Season == starting && world.DayInSeason == 1,
                $"dawn of day {lastDay + 1} should start {starting}");
            world.Tick(.5f, sleeping: true);
        }
        Require(announced.Count == 4 && announced[0] == (Season.Summer, 31, 1) && announced[1] == (Season.Autumn, 61, 1)
            && announced[2] == (Season.Winter, 91, 1) && announced[3] == (Season.Spring, 121, 1),
            "the simulation should announce each new season once, at the first dawn of that season");
    }

    private static void CheckTheCalendarSurvivesSavingAndLoading(GameData data) {
        var world = EmptyWorld(data);
        float dawn = 90 * data.DaySeconds;
        SkipClock(world, dawn - world.Time - .5f);
        var loaded = EmptyWorld(data);
        int changes = 0;
        loaded.SeasonChanged += _ => changes++;
        loaded.Deserialize(world.Serialize());
        Require(loaded is { Day: 90, Season: Season.Autumn, DayInSeason: 30 } && changes == 0,
            "loading the last night of autumn should restore the calendar without starting a season");
        RunUntilDawn(loaded);
        Require(loaded is { Day: 91, Season: Season.Winter, DayInSeason: 1 } && changes == 1,
            "the loaded settlement should start winter once when dawn arrives");
    }
}
