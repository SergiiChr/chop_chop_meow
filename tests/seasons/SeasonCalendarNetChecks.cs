using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SeasonCalendarNetScene => new("seasons", null,
        HostAdvancesThroughTheFirstDawnOfAutumn, GuestSeesTheCalendarTurnToAutumn);

    private async Task HostAdvancesThroughTheFirstDawnOfAutumn(PlayerState guest) {
        // Leave time for the guest to see day 60 before advancing through the last stretch of night.
        float beforeDawn = 60 * Hosted.Data.DaySeconds - Hosted.Data.HourSeconds;
        SkipClock(Hosted, beforeDawn - Hosted.Time);
        await Signaled("guest-saw-summer");
        RunUntilDawn(Hosted);
        Require(Hosted is { Day: 61, Season: Season.Autumn, DayInSeason: 1 }, "the host should reach the first day of autumn");
    }

    private async Task GuestSeesTheCalendarTurnToAutumn() {
        await Until(() => world is { Day: 60, Season: Season.Summer, DayInSeason: 30 } && HasLabel(corner.Clock, "Summer"),
            "the guest's clock showing the last day of summer");
        var label = corner.Clock.FindChildren("*", "Label", true, false).OfType<Label>()
            .FirstOrDefault(text => text.Text.StartsWith("Summer"));
        Require(label is { Text: "Summer", HorizontalAlignment: HorizontalAlignment.Center }, "the clock should show the season name alone, centered below the time");
        Signal("guest-saw-summer");
        await Until(() => world is { Day: 61, Season: Season.Autumn, DayInSeason: 1 } && label.Text == "Autumn",
            "the guest's clock changing to the first day of autumn");
    }
}
