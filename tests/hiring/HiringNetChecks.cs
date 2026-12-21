using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene HiringNetScene => new("hiring-tiers", null, HostSeesTheGuestsSkilledHire, GuestHiresASkilledWorker);

    private async Task HostSeesTheGuestsSkilledHire(PlayerState guest) {
        // The guest checks the contents of the starter backpack before this scene adds coins.
        await Signaled("hiring-guest-ready");
        var post = Hosted.Add(ThingKind.Signpost, guest.Pos + new Vector2(1, 0));
        int coins = guest.Backpack[Inventory.Coins];
        Give(guest, Inventory.Coins, 250);
        Signal("hiring-post", post.Id.ToString(CultureInfo.InvariantCulture));
        var worker = await Until(() => Hosted.Workers.FirstOrDefault(w => w.Tier == WorkerTier.Skilled), w => w != null,
            "the host accepting the guest's Skilled hiring offer");
        Require(worker!.Wage == 50 && guest.Backpack[Inventory.Coins] == coins, "The host must charge the guest 250 coins and record the Skilled worker's 50-coin wage.");
        await Signaled("hiring-tier-shown");
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == post);
    }

    private async Task GuestHiresASkilledWorker() {
        Signal("hiring-guest-ready");
        int postId = int.Parse(await Signaled("hiring-post"), CultureInfo.InvariantCulture);
        var post = await Until(() => world.Find(postId), t => t != null, "the guest seeing the hiring post");
        kit.Run(() => world.Hire(post!, WorkerTier.Skilled));
        await Until(() => world.Workers.Any(w => w is { Tier: WorkerTier.Skilled, Wage: 50 }), "the guest receiving the worker's tier and wage from the host");
        Signal("hiring-tier-shown");
    }
}
