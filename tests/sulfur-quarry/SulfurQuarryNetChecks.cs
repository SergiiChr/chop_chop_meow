using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene SulfurQuarryNetScene => new("sulfur-quarry", null, HostRunsGuestQuarry, GuestSeesTheQuarryCrewWork);

    private async Task HostRunsGuestQuarry(PlayerState guest) {
        var center = SulfurQuarrySteps.CraterFloor;
        var home = guest.Pos;
        Warp(guest, center + Vector2.Right * 3.25f);
        Signal("sulfur-quarry-site");
        await Until(() => Hosted.ThingsOf(ThingKind.SulfurQuarry).Count == 1, "the guest placing the quarry on the host");
        var quarry = Hosted.ThingsOf(ThingKind.SulfurQuarry)[0];
        Require(quarry.Pos == center, $"the host should place the quarry on the crater floor near the guest's aim, but placed it at {quarry.Pos}");
        var worker = AddWorker(Hosted, quarry.Pos + Vector2.Down * 1.75f);
        worker.Tool = "steel_pick";
        Hosted.SetDuty(worker, quarry, JobKind.Mine, true);
        await Until(() => quarry.Output![SulfurDeposit.Item] > 0, "the host collecting Sulfur into the quarry output");
        await Signaled("sulfur-quarry-work-seen");
        Hosted.Fire(worker);
        RemoveThings(Hosted, thing => thing == quarry);
        Warp(guest, home);
    }

    private async Task GuestSeesTheQuarryCrewWork() {
        await CloseWithEsc();
        await Signaled("sulfur-quarry-site");
        var center = SulfurQuarrySteps.CraterFloor;
        await Until(() => world.Player.DistanceTo(center + Vector2.Right * 3.25f) < .04f, "the guest reaching the quarry site");
        int siteWarp = world.Me.Warp;
        await KeyStroke(Key.B);
        await DoubleClick("build_sulfur_quarry");
        float uncut = world.WalkingHeight(center);
        await Click(view.Screen(center, world.WalkingHeight(center)));
        await Until(() => world.ThingsOf(ThingKind.SulfurQuarry).Count == 1, "the guest receiving the completed quarry");
        var quarry = world.ThingsOf(ThingKind.SulfurQuarry)[0];
        Require(world.WalkingHeight(center) < uncut - .8f && world.CanStand(center) && !world.CanStand(center + Vector2.Right * 2),
            "the guest should enter the lower working floor and stop at the terraced wall");
        Require(view.TryGroundPoint(view.Screen(center, world.WalkingHeight(center)), out var hit) && hit.DistanceTo(center) < .02f,
            "the pointer should reach the bottom of the cut");
        await Until(() => Named("output_sulfur") != null, "the quarry output slot appearing after placement");
        await Until(() => world.Workers.Any(w => w.Assignment == quarry.Id && w.WorkState == WorkerWorkState.Digging && w.Timer > 0),
            "the guest receiving the breaking movement and its time");
        await Until(() => world.Workers.Any(w => w.Assignment == quarry.Id && w.WorkState == WorkerWorkState.QuarryCollecting
            && w.Timer > SulfurQuarry.BreakSeconds && w.Timer < SulfurQuarry.CarryStart),
            "the guest receiving the distinct collection movement");
        await Until(() => world.Workers.Any(w => w.Assignment == quarry.Id && SulfurQuarry.CarryingToPallet(w)),
            "the guest seeing the miner walk to the pallet with Sulfur");
        await Until(() => world.Workers.Any(w => w.Assignment == quarry.Id && SulfurQuarry.DroppingAtPallet(w)),
            "the guest seeing the miner unload onto the pallet");
        await Until(() => quarry.Output![SulfurDeposit.Item] > 0, "the guest receiving the Sulfur completed by the crew");
        await CloseWithEsc();
        Signal("sulfur-quarry-work-seen");
        await Until(() => world.Me.Warp != siteWarp && world.Find(quarry.Id) == null, "the guest returning from the quarry");
    }
}
