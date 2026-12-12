using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A guest orders a worker to gather berries from the resource menu and can take the order away again.</summary>
    private NetScene GatheringNetScene => new("gathering", null, HostReceivesTheGuestsGatherOrder, GuestOrdersGatheringFromTheResourceMenu);

    private async Task HostReceivesTheGuestsGatherOrder(PlayerState guest) {
        var worker = AddWorker(Hosted, guest.Pos + Vector2.Left * 2);
        Signal("gathering-worker", worker.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => worker.Jobs is [Duty { Job: JobKind.Gather, Kind: ThingKind.Berries }],
            "the host receiving the guest's berry-gathering order", 12);
        await Until(() => worker.Jobs.Count == 0, "the host removing the order the guest took away", 8);
        await Signaled("gathering-order-cleared");
        Hosted.Fire(worker);
    }

    private async Task GuestOrdersGatheringFromTheResourceMenu() {
        await CloseWithEsc();
        int worker = int.Parse(await Signaled("gathering-worker"), CultureInfo.InvariantCulture);
        await Until(() => world.Workers.Any(w => w.Id == worker), "the guest receiving the worker's crew card", 10);
        await KeyStroke(Key.H);
        await Click(Named($"crew_{worker}")!);
        await Click(FindButton(panel, "Gather…")!);
        await Until(() => resourceList.FindChild("gather_berries", true, false) is Button { Visible: true },
            "the guest seeing the berry choice in the resource list", 3);
        await Click((Button)resourceList.FindChild("gather_berries", true, false));
        await Until(() => world.Workers.Single(w => w.Id == worker).Jobs is [Duty { Job: JobKind.Gather, Kind: ThingKind.Berries }],
            "the guest seeing the host's berry-gathering order", 8);
        Button? remove = null;
        await Until(() => {
            var order = (Duty)world.Workers.Single(w => w.Id == worker).Jobs[0];
            remove = Named($"drop_gather_{order.Thing}");
            return remove?.IsVisibleInTree() == true;
        }, "the order appearing on the worker page", 5);
        await Click(remove!);
        await Until(() => world.Workers.Single(w => w.Id == worker).Jobs.Count == 0, "the guest seeing the order removed", 8);
        await CloseWithEsc();
        Signal("gathering-order-cleared");
    }
}
