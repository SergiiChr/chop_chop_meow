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
        // RatNetScene leaves fed rats by the starting camp.
        var foodAt = Terrain.Point(124, -12);
        var home = Hosted.RatBurrows.Establish(foodAt + new Vector2(0, 3.5f));
        var trees = PlantOwlHabitat(Hosted, home.Pos);
        var pile = Hosted.Add(ThingKind.Pile, foodAt);
        pile.Inventory.Add("berries", 24);
        StartRatNight(Hosted);
        ShutDens(Hosted);
        NourishEveryone(Hosted);
        Signal("owl-prey", home.Id.ToString());
        await Until(() => home.Rat == null, "the server's owl taking the rat", 10);
        await Signaled("owl-guest-sees-hunt");
        RemoveThings(Hosted, t => t == pile || trees.Contains(t));
        EndRatNight(Hosted);
        Hosted.QuietNights = quiet;
    }

    private async Task GuestSeesTheSameHunt() {
        int home = int.Parse(await Signaled("owl-prey"));
        await Until(() => world.Owls.Flights.Any(owl => owl.TargetBurrow == home && owl.Height > 1 && owl.Pos != Vector2.Zero)
            && world.RatBurrows.Burrows.Any(burrow => burrow.Id == home && burrow.Rat is { AboveGround: true }),
            "the guest receiving the moving owl and its exposed prey", 10);
        int tracked = world.Owls.Flights.First(owl => owl.TargetBurrow == home).Id;
        await Until(() => world.RatBurrows.Burrows.Any(burrow => burrow.Id == home && burrow.Rat == null)
            && world.Owls.Flights.All(owl => owl.Id != tracked), "the empty burrow and the owl leaving the guest's world", 10);
        Signal("owl-guest-sees-hunt");
    }
}
