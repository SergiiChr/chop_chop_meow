using System.Linq;
using System.Threading.Tasks;
using static Checks;
using static DeerSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene DeerNetScene => new("valley-deer", null, HostSharesDeerVisit, GuestSeesDeerVisit);

    private async Task HostSharesDeerVisit(PlayerState guest) {
        var bush = PutBushInDeerHabitat(Hosted);
        var trail = UntilHoofprints(Hosted, bush);
        var deer = Hosted.Deer.Herd.First(d => d.Pos.DistanceTo(trail.Pos) < 1.5f);
        Signal("valley-deer-browsed", $"{deer.Id},{bush.Id}");
        await Signaled("valley-deer-seen");
        RemoveThings(Hosted, t => t == bush);
    }

    private async Task GuestSeesDeerVisit() {
        var ids = (await Signaled("valley-deer-browsed")).Split(',');
        int deerId = int.Parse(ids[0]), bushId = int.Parse(ids[1]);
        await Until(() => world.Deer.Find(deerId) is ValleyDeer deer && deer.Distance > 0 &&
            world.Find(bushId) is Thing { Remaining: 21 } bush &&
            world.Deer.Hoofprints.Any(mark => mark.Bush == bushId && mark.Pos.DistanceTo(bush.Pos) < 1.25f),
            "the guest receiving the moving deer, browsed bush and hoofprints", 8);
        Signal("valley-deer-seen");
    }
}
