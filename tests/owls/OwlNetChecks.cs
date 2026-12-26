using System.Linq;
using System.Threading.Tasks;
using Godot;
using static OwlSteps;
using static RatSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene OwlNetScene => new("owls", null, HostWatchesTheOwlHunt, GuestSeesTheSameHunt);

    private async Task HostWatchesTheOwlHunt(PlayerState guest) {
        bool quiet = Hosted.QuietNights;
        Hosted.QuietNights = true;
        // RatNetScene leaves fed rats by the starting camp. With no food here, the rat stays out searching.
        var home = Hosted.RatBurrows.Establish(Terrain.Point(124, -12));
        var trees = PlantOwlHabitat(Hosted, home.Pos);
        StartRatNight(Hosted);
        ShutDens(Hosted);
        NourishEveryone(Hosted);
        Signal("owl-prey", home.Id.ToString());
        var owl = (await Until(() => Hosted.Owls.Flights.FirstOrDefault(owl => owl.TargetBurrow == home.Id), owl => owl != null, "the server's owl launching", 10))!;
        // The hunt lasts about a second, so a guest that stalls would only see the rat gone.
        // The owl dives from far up until the guest has seen it, then finishes from its tree's height.
        float launchHeight = owl.Height;
        owl.Height += 200;
        await Signaled("owl-guest-sees-flight");
        owl.Height = launchHeight;
        await Until(() => home.Rat == null, "the server's owl taking the rat", 10);
        await Signaled("owl-guest-sees-hunt");
        RemoveThings(Hosted, trees.Contains);
        EndRatNight(Hosted);
        Hosted.QuietNights = quiet;
    }

    private async Task GuestSeesTheSameHunt() {
        int home = int.Parse(await Signaled("owl-prey"));
        await Until(() => world.Owls.Flights.Any(owl => owl.TargetBurrow == home && owl.Height > 1 && owl.Pos != Vector2.Zero)
            && world.RatBurrows.Burrows.Any(burrow => burrow.Id == home && burrow.Rat is { AboveGround: true }),
            "the guest receiving the moving owl and its exposed prey", 10);
        int tracked = world.Owls.Flights.First(owl => owl.TargetBurrow == home).Id;
        Signal("owl-guest-sees-flight");
        await Until(() => world.RatBurrows.Burrows.Any(burrow => burrow.Id == home && burrow.Rat == null)
            && world.Owls.Flights.All(owl => owl.Id != tracked), "the empty burrow and the owl leaving the guest's world", 10);
        Signal("owl-guest-sees-hunt");
    }
}
