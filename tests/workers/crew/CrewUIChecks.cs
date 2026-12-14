using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunCrewUIChecks() {
        await TestClean(CheckCrewCardsSwitchTheWorkerPageBesideTheOverview);
        await TestClean(CheckChoosingAGatherResourceKeepsTheCrewAndWorkerPagesOpen);
        await TestClean(CheckCrewRefreshesWhenOneWorkerReplacesAnother);
    }

    /// <summary>Two crew cards open their worker pages on the left while the crew overview stays at its scroll position.</summary>
    private async Task CheckCrewCardsSwitchTheWorkerPageBesideTheOverview() {
        var workers = Enumerable.Range(0, 12).Select(_ => AddWorker(Hosted, Hosted.Player + Vector2.One * 6)).ToArray();
        Settle();
        await KeyStroke(Key.H);
        var first = Named($"crew_{workers[0].Id}")!;
        var overview = panel.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().First(rows => rows.IsAncestorOf(first));
        await Until(() => overview.GetVScrollBar().IsVisibleInTree(), "the crew overview becoming scrollable", 2);
        await Wheel(layer.Transform * overview.GetGlobalRect().GetCenter());
        int offset = overview.ScrollVertical;
        Require(offset > 0, "The mouse wheel must scroll the crew overview down.");

        var cards = workers.Where(w => Named($"crew_{w.Id}") is Button card && overview.GetGlobalRect().Encloses(card.GetGlobalRect()))
            .Take(2).ToArray();
        Require(cards.Length == 2, "Two worker cards must be in view after scrolling the crew overview.");
        foreach (var worker in cards) {
            await Click($"crew_{worker.Id}");
            Require(IsInstanceValid(overview) && overview.IsVisibleInTree() && ShownPage() == "Your crew",
                $"Opening {worker.Name}'s page must keep Your crew open.");
            await Until(() => ui.FindChildren("*", "Label", true, false).OfType<Label>().Any(label =>
                label.IsVisibleInTree() && label.Text == worker.Name && label.GetGlobalRect().HasArea()
                && label.GetGlobalRect().End.X <= overview.GetGlobalRect().Position.X),
                $"{worker.Name}'s page heading appearing to the left of Your crew", 2);
            Require(overview.ScrollVertical == offset, "Picking another worker must leave the crew overview scrolled to the same cards.");
        }

        await KeyStroke(Key.Escape);
        Require(OnPage(ResourceList.GatherButton) == null && overview.IsVisibleInTree() && overview.ScrollVertical == offset,
            "Escape must close the worker page and leave the crew overview at the same cards.");
        await CloseWithEsc();
        foreach (var worker in workers) Hosted.Fire(worker);
        Settle();
    }

    private async Task CheckChoosingAGatherResourceKeepsTheCrewAndWorkerPagesOpen() {
        var worker = AddWorker(Hosted, Hosted.Player + Vector2.One * 6);
        Settle();
        await KeyStroke(Key.H);
        await Click($"crew_{worker.Id}");
        await Click(ResourceList.GatherButton);
        await Click(await ShownResourceChoice("gather_berries"));
        await Until(() => !resourceList.Visible && world.Workers.Single(w => w.Id == worker.Id).Jobs is [Duty { Job: JobKind.Gather, Kind: ThingKind.Berries }],
            "the resource list closing and the worker receiving the berry-gathering order", 3);
        Require(ShownPage() == "Your crew" && OnPage(ResourceList.GatherButton)?.IsVisibleInTree() == true,
            "Choosing a resource must keep the crew overview and the worker page open.");

        await Click("crew_worker_close");
        Require(ShownPage() == "Your crew" && OnPage(ResourceList.GatherButton) == null,
            "The worker page's close button must leave the crew overview open.");
        await CloseWithEsc();
        Hosted.Fire(worker);
        Settle();
    }

    private async Task CheckCrewRefreshesWhenOneWorkerReplacesAnother() {
        var at = Hosted.Player + Vector2.One * 6;
        var bench = Hosted.Add(ThingKind.Bench, at + Vector2.Right * 3);
        var remaining = AddWorker(Hosted, at);
        var leaving = AddWorker(Hosted, at + Vector2.Right);
        Hosted.SetDuty(remaining, bench, JobKind.Produce, true);
        Settle();
        await KeyStroke(Key.H);
        await Click($"crew_{remaining.Id}");
        Hosted.Fire(leaving);
        var hired = AddWorker(Hosted, at + Vector2.Right);
        Settle();

        await Until(() => Named($"crew_{leaving.Id}") == null && WorkersInOrder("crew", hired, remaining),
            "the new unassigned worker replacing the dismissed worker in the open crew overview", 3);
        Require(ShownPage() == "Your crew" && OnPage(ResourceList.GatherButton) != null,
            "The remaining worker's page must stay open when the crew changes in the same update.");

        await Click("crew_worker_close");
        await CloseWithEsc();
        Hosted.Fire(remaining);
        Hosted.Fire(hired);
        RemoveThings(Hosted, t => t == bench);
        Settle();
    }
}
