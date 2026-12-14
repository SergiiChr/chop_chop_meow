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
        var post = Hosted.Add(ThingKind.Signpost, guest.Pos + new Vector2(1, 0));
        Signal("hiring-post", post.Id.ToString(CultureInfo.InvariantCulture));
        var worker = await Until(() => Hosted.Workers.FirstOrDefault(w => w.Tier == WorkerTier.Skilled), w => w != null,
            "the host accepting the guest's Skilled hiring offer");
        Require(worker!.Wage == 26, "The host must record the selected wage independently of the Skilled tier.");
        await Signaled("hiring-tier-shown");
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == post);
    }

    private async Task GuestHiresASkilledWorker() {
        int postId = int.Parse(await Signaled("hiring-post"), CultureInfo.InvariantCulture);
        var post = await Until(() => world.Find(postId), t => t != null, "the guest seeing the hiring post");
        kit.Run(() => world.Hire(post!, world.Data.HireOffers.Single(o => o.Upfront == 0), WorkerTier.Skilled));
        await Until(() => world.Workers.Any(w => w is { Tier: WorkerTier.Skilled, Wage: 26 }), "the guest receiving the worker's tier and wage from the host");
        Signal("hiring-tier-shown");
    }
}
