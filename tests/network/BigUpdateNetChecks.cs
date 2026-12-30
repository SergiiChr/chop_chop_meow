using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A change too big for one packet is sent once, not again with every update until the guest confirms it.</summary>
    private NetScene BigUpdateNetScene => new("big-update", null, HostSendsABigUpdateOnce, GuestSeesTheBigUpdate);

    private const int BigUpdateThings = 200;

    private async Task HostSendsABigUpdateOnce(PlayerState guest) {
        int before = hosted!.Net.BigUpdates;
        var coal = Enumerable.Range(0, BigUpdateThings).Select(i => Hosted.Add(ThingKind.LooseCoal, NetCoal + Vector2.FromAngle(i) * (i * .004f))).ToHashSet();
        Signal("big-update-sent");
        await Signaled("big-update-seen");
        RemoveThings(Hosted, coal.Contains);
        Signal("big-update-removed");
        await Signaled("big-update-gone");
        int sent = hosted.Net.BigUpdates - before;
        // At thirty updates a second the line's lag alone would fit about five repeats of each.
        Require(sent is >= 1 and <= 4, $"The added and removed coal should take about one big update each, not {sent}.");
    }

    private async Task GuestSeesTheBigUpdate() {
        await Signaled("big-update-sent");
        await Until(() => world.ThingsOf(ThingKind.LooseCoal).Count >= BigUpdateThings, "the guest seeing the added coal");
        Signal("big-update-seen");
        await Signaled("big-update-removed");
        await Until(() => world.ThingsOf(ThingKind.LooseCoal).Count < BigUpdateThings, "the guest seeing the coal gone");
        Signal("big-update-gone");
    }
}
