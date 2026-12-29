using System.Threading.Tasks;
using Godot;
using static BerryPlantingSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BerryPlantingNetScene => new("berry planting", null, HostSharesABerryBushBeforeAndAfterFirstFruit, GuestSeesABerryBushBeforeAndAfterFirstFruit);

    private async Task HostSharesABerryBushBeforeAndAfterFirstFruit(PlayerState guest) {
        float day = Hosted.Data.DaySeconds;
        int daysPerYear = 4 * SeasonCalendar.DaysPerSeason;
        int yearStart = (Hosted.Day - 1) / daysPerYear * daysPerYear;
        float springDawn = (yearStart + daysPerYear) * day;
        if (Hosted.Time >= springDawn - 3 * day) springDawn += daysPerYear * day;
        float winterDawn = springDawn - SeasonCalendar.DaysPerSeason * day;
        if (Hosted.Time < winterDawn) {
            SkipClock(Hosted, winterDawn - Hosted.Time - 1);
            Hosted.Tick(1);
        }
        var hole = Hosted.Add(ThingKind.Hole, (Hosted.Player + Vector2.Right * 2).Round());
        var bush = PlantABerryBush(Hosted, hole);
        Signal("planted-bush", bush.Id.ToString());
        await Signaled("guest-saw-growing-bush");
        SkipClock(Hosted, 2 * day);
        Hosted.Tick(0);
        await Signaled("guest-saw-first-fruit-waiting");
        SkipClock(Hosted, springDawn - Hosted.Time - 1);
        Hosted.Tick(1);
        await Signaled("guest-saw-spring-berries");
        RemoveThings(Hosted, t => t == bush);
    }

    private async Task GuestSeesABerryBushBeforeAndAfterFirstFruit() {
        int id = int.Parse(await Signaled("planted-bush"));
        await Until(() => world.Season == Season.Winter && world.Find(id) is { FirstBerryFruitAt: > 0, Remaining: 0 } growing
            && world.Time < growing.FirstBerryFruitAt, "the guest seeing the growing bush before its first fruit is due", 8);
        Signal("guest-saw-growing-bush");
        await Until(() => world.Season == Season.Winter && world.Find(id) is { FirstBerryFruitAt: > 0, Remaining: 0 } waiting
            && world.Time >= waiting.FirstBerryFruitAt && world.GatherBlock(waiting)?.Contains("spring") == true,
            "the guest seeing the overdue first crop wait for spring", 8);
        Signal("guest-saw-first-fruit-waiting");
        await Until(() => world.Season == Season.Spring && world.Find(id) is { FirstBerryFruitAt: 0, Remaining: 24 },
            "the guest seeing first fruit on the same bush in spring", 8);
        Signal("guest-saw-spring-berries");
    }
}
