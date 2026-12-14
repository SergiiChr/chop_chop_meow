using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene VolcanoCraterNetScene => new("volcano-crater", null, HostSeesGuestGatherSulfur, GuestGathersSulfur);

    private async Task HostSeesGuestGatherSulfur(PlayerState guest) {
        var deposit = Hosted.ThingsOf(ThingKind.SulfurDeposit)[0];
        var home = guest.Pos;
        int hostSulfur = Hosted.Backpack[SulfurDeposit.Item], guestSulfur = guest.Backpack[SulfurDeposit.Item];
        int stock = deposit.Remaining;
        Warp(guest, deposit.Pos + Vector2.Right);
        Signal("volcano-crater-ready");
        await Until(() => guest.Backpack[SulfurDeposit.Item] > guestSulfur, "the guest gathering Sulfur on the host");
        Require(guest.Backpack[SulfurDeposit.Item] - guestSulfur == stock - deposit.Remaining, "the host should deduct what the guest gathered from the shared deposit");
        Require(Hosted.Backpack[SulfurDeposit.Item] == hostSulfur, "the guest's Sulfur should stay in their backpack");
        await Signaled("volcano-crater-gathered");
        Warp(guest, home);
        Drop(guest, SulfurDeposit.Item, guest.Backpack[SulfurDeposit.Item] - guestSulfur);
    }

    private async Task GuestGathersSulfur() {
        await Signaled("volcano-crater-ready");
        var deposit = world.ThingsOf(ThingKind.SulfurDeposit)[0];
        int stock = deposit.Remaining;
        int sulfur = world.Backpack[SulfurDeposit.Item];
        await Until(() => world.Player.DistanceTo(deposit.Pos + Vector2.Right) < .04f, "the guest standing on the crater floor");
        var held = RightPress(deposit.Pos, world.WalkingHeight(deposit.Pos) + .27f);
        try {
            await Until(() => deposit.Remaining < stock && world.Backpack[SulfurDeposit.Item] > sulfur,
                "the guest seeing the Sulfur in their backpack and the deposit worked down");
        } finally { RightRelease(held); }
        await CloseWithEsc();
        Signal("volcano-crater-gathered");
    }
}
