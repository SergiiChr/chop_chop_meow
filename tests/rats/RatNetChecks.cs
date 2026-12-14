using System.Linq;
using System.Threading.Tasks;
using Godot;
using static RatSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene RatNetScene => new("rats", null, HostSeesARatForageFromAnOpenPile, GuestSeesTheRatAndFoodChange);

    private async Task HostSeesARatForageFromAnOpenPile(PlayerState guest) {
        bool quiet = Hosted.QuietNights;
        Hosted.QuietNights = true;
        var home = BurrowNearSpawn(Hosted);
        var pile = Hosted.Add(ThingKind.Pile, Terrain.Spawn + new Vector2(0, 7.5f));
        pile.Inventory.Add("berries", 3);
        StartRatNight(Hosted);
        ShutDens(Hosted);
        NourishEveryone(Hosted);
        Signal("rat-and-pile", $"{home.Id} {pile.Id}");
        await Until(() => home.Rat is { Activity: RatActivity.Eating } && pile.Inventory["berries"] == 2, "the host rat taking one berry", 10);
        await Signaled("rat-guest-sees-meal");
        RemoveThings(Hosted, t => t.Id == pile.Id);
        EndRatNight(Hosted);
        Hosted.QuietNights = quiet;
    }

    private async Task GuestSeesTheRatAndFoodChange() {
        string[] ids = (await Signaled("rat-and-pile")).Split(' ');
        int home = int.Parse(ids[0]), pile = int.Parse(ids[1]);
        await Until(() => world.RatBurrows.Burrows.Any(b => b.Id == home && b.Rat is { AboveGround: true }), "the host rat coming out on the guest", 10);
        await Until(() => world.RatBurrows.Burrows.Any(b => b.Id == home && b.Rat is { Activity: RatActivity.Eating or RatActivity.Returning or RatActivity.FedAtHome })
            && world.Find(pile)?.Inventory["berries"] == 2, "the host rat and the guest's copy of the pile changing together", 10);
        Signal("rat-guest-sees-meal");
    }
}
