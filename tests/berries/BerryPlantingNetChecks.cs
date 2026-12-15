using System.Threading.Tasks;
using Godot;
using static BerryPlantingSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene BerryPlantingNetScene => new("berry planting", null, HostSharesABerryBushBeforeAndAfterFirstFruit, GuestSeesABerryBushBeforeAndAfterFirstFruit);

    private async Task HostSharesABerryBushBeforeAndAfterFirstFruit(PlayerState guest) {
        var hole = Hosted.Add(ThingKind.Hole, (Hosted.Player + Vector2.Right * 2).Round());
        var bush = PlantABerryBush(Hosted, hole);
        Signal("planted-bush", bush.Id.ToString());
        await Signaled("guest-saw-growing-bush");
        SkipClock(Hosted, 120 * Hosted.Data.DaySeconds - Hosted.Time - Hosted.Data.HourSeconds);
        RunUntilDawn(Hosted);
        await Signaled("guest-saw-first-fruit");
        RemoveThings(Hosted, t => t == bush);
    }

    private async Task GuestSeesABerryBushBeforeAndAfterFirstFruit() {
        int id = int.Parse(await Signaled("planted-bush"));
        await Until(() => world.Season == Season.Winter && world.Find(id) is { FirstBerryFruitAt: > 0 } growing
            && world.ResourceStock(growing) == 0, "the guest seeing the growing bush during winter", 8);
        Signal("guest-saw-growing-bush");
        await Until(() => world.Season == Season.Spring && world.Find(id) is { FirstBerryFruitAt: 0 } mature
            && world.ResourceStock(mature) == 24, "the guest seeing first fruit on the same bush in spring", 8);
        Signal("guest-saw-first-fruit");
    }
}
