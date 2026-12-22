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
        await Click($"crew_{worker}");
        await Click(FindButton(panel, "Gather…")!);
        await Click(await ShownResourceChoice("gather_berries"));
        await Until(() => world.Workers.Single(w => w.Id == worker).Jobs is [Duty { Job: JobKind.Gather, Kind: ThingKind.Berries }],
            "the guest seeing the host's berry-gathering order", 8);
        // The order names no bush until the worker picks one, and the row's button is named after the bush, so it is found by its row.
        var drop = await Until(() => OnPage("job_0")?.GetChildren().OfType<Button>().FirstOrDefault(b => b.Name.ToString().StartsWith("drop_gather_")),
            button => button != null, "the berry order's button to take it away", 3);
        await Click(drop!);
        await Until(() => world.Workers.Single(w => w.Id == worker).Jobs.Count == 0, "the guest seeing the order removed", 8);
        await CloseWithEsc();
        Signal("gathering-order-cleared");
    }
}
