namespace ChopChopMeow;

public enum Season { Spring, Summer, Autumn, Winter }

/// <summary>Derives the season from the settlement's one-based day on the saved world clock.</summary>
internal static class SeasonCalendar {
    public const int DaysPerSeason = 30;
    private const int SeasonsPerYear = 4;

    public static Season OnDay(int day) => (Season)(((day - 1) / DaysPerSeason) % SeasonsPerYear);
    /// <summary>The settlement day when this season first arrives.</summary>
    public static int FirstDayOf(Season season) => (int)season * DaysPerSeason + 1;
    public static int DayInSeason(int day) => (day - 1) % DaysPerSeason + 1;
}
