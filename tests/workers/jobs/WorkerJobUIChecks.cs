using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {

    private async Task RunWorkerJobUIChecks() {
        await TestClean(CheckWorkerPageFollowsItsJobs);
        await TestClean(CheckWorkerPageShowsWhatEachPlaceIsSetToMake);
        await TestClean(CheckDraggingAJobBelowAnotherMakesItComeAfter);
        await TestClean(CheckWorkerAssignmentFitsAndScrollsToTheLastWorker);
        await TestClean(CheckWorkerAssignmentSortsByTotalJobs);
        await TestClean(CheckWorkerAssignmentSearchFiltersByName);
    }

    private async Task CheckWorkerAssignmentFitsAndScrollsToTheLastWorker() {
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        var crew = Enumerable.Range(0, 32).Select(i => AddWorker(Hosted, world.Player + new Vector2(4 + i % 8, 4 + i / 8))).ToArray();
        var last = crew[^1];
        await OpenHaulAssignment(bench, last);
        Require(ui.GetGlobalRect().Encloses(panel.Workers.GetGlobalRect()),
            $"The open Worker assignment window must fit entirely on screen, but it is {panel.Workers.GetGlobalRect()} inside {ui.GetGlobalRect()}.");
        var scroll = panel.Workers.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>()
            .FirstOrDefault(c => c.GetVScrollBar().IsVisibleInTree());
        Require(scroll != null, "The long worker list must show a vertical scrollbar.");
        CheckBox tick = (CheckBox)Named($"duty_{last.Id}")!;
        Require(!scroll!.GetGlobalRect().HasPoint(tick.GetGlobalRect().GetCenter()), "The last worker must start below the visible part of the list.");
        for (int i = 0; i < crew.Length && !scroll.GetGlobalRect().Encloses(tick.GetGlobalRect()); i++)
            await Wheel(scroll.GetGlobalTransformWithCanvas() * (scroll.Size / 2));
        Require(scroll.GetGlobalRect().Encloses(tick.GetGlobalRect()), "Scrolling must bring the last worker's checkbox fully into view.");
        // Click the visible row directly so the check cannot silently scroll it into view itself.
        await Click(tick.GetGlobalTransformWithCanvas() * (tick.Size / 2));
        await Until(() => World.HasDuty(last, bench.Id, JobKind.Haul), "the last worker being assigned to Haul", 2);
        await Click(Named("worker_window_close")!);
        Require(!panel.Workers.Visible, "The close button must remain reachable after scrolling.");
        await CloseWorkerAssignment(bench, crew);
    }

    private async Task CheckWorkerAssignmentSortsByTotalJobs() {
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        var chest = Hosted.Add(ThingKind.Chest, world.Player + new Vector2(4, 3));
        var workerSpot = world.Player + new Vector2(4, 4);
        var busy = AddWorker(Hosted, workerSpot);
        var first = AddWorker(Hosted, workerSpot);
        var free = AddWorker(Hosted, workerSpot);
        var second = AddWorker(Hosted, workerSpot);
        Hosted.SetDuty(busy, chest, JobKind.Haul, true);
        Hosted.SetDuty(busy, bench, JobKind.Haul, true);
        Hosted.SetDuty(first, bench, JobKind.Produce, true);
        Hosted.SetDuty(second, chest, JobKind.Haul, true);
        await OpenHaulAssignment(bench, second);
        Require(WorkerRowsInOrder(free, first, second, busy),
            "The free worker must be above both workers with one job, who stay in crew order, and the worker with two jobs must be last.");
        Hosted.SetDuty(busy, bench, JobKind.Haul, false);
        await Until(() => WorkerRowsInOrder(free, busy, first, second), "the open list moving a worker who lost a job into crew order with its one-job workers", 2);
        await CloseWorkerAssignment(bench, [busy, first, free, second]);
        RemoveThings(Hosted, t => t == chest); Settle();
    }

    private async Task CheckWorkerAssignmentSearchFiltersByName() {
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        var workerSpot = world.Player + new Vector2(4, 4);
        var bramble = AddWorker(Hosted, workerSpot); bramble.Name = "Bramble";
        var amber = AddWorker(Hosted, workerSpot); amber.Name = "Amber";
        var rowan = AddWorker(Hosted, workerSpot); rowan.Name = "Rowan";
        Hosted.SetDuty(bramble, bench, JobKind.Produce, true);
        await OpenHaulAssignment(bench, rowan);
        var fullCrew = VisibleWorkerRows().ToArray();
        var search = await Until(() => OnPage("worker_search") as LineEdit, field => field is { Visible: true }, "the worker name search", 2);
        await Click(search!);
        var stood = world.Player;
        await Holding(Key.D, async () => await Frames(6));
        await KeyStroke(Key.B);
        Require(world.Player.IsEqualApprox(stood) && panel.Page == Page.Inspect, "Typing in the worker search must leave the player still and the inspect page open.");
        await Type("MB");
        await Until(() => VisibleWorkerRows().SequenceEqual([amber.Name, bramble.Name]),
            "a case-insensitive match inside each name, keeping the workers sorted by job count", 2);
        await Type("X");
        await Until(() => !VisibleWorkerRows().Any() && panel.Workers.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(label => label.IsVisibleInTree() && label.Text == "No workers match."), "the empty search result", 2);
        await ClearWorkerSearch(search!);
        await Until(() => VisibleWorkerRows().SequenceEqual(fullCrew), "the full sorted crew returning after clearing the search", 2);
        await Click(search!);
        await Type("MB");
        await Until(() => VisibleWorkerRows().SequenceEqual([amber.Name, bramble.Name]), "the two matching workers", 2);
        await Click(Named($"duty_{bramble.Id}")!);
        await Until(() => World.HasDuty(bramble, bench.Id, JobKind.Haul), "assigning Haul to a worker found by name", 2);
        await Click(Named("worker_window_close")!);
        await CloseWorkerAssignment(bench, [bramble, amber, rowan]);
    }

    private async Task CheckWorkerPageShowsWhatEachPlaceIsSetToMake() {
        var (bench, worker) = await OpenBenchWorkerPage();
        Texture2D? Made() => OnPage($"made_{bench.Id}") is { Visible: true } cup ? cup.GetChild<TextureRect>(0).Texture : null;
        await Until(() => Made() == Icons.Of("planks"), "the bench's jobs showing planks", 2);
        Hosted.SetRecipe(bench, "crate");
        await Until(() => Made() == Icons.Of("crate"), "the bench's jobs following it to crates", 2);
        await CloseWorkerPage(bench, worker);
    }

    private async Task CheckDraggingAJobBelowAnotherMakesItComeAfter() {
        var (bench, worker) = await OpenBenchWorkerPage();
        float Row(string job) => Named($"drop_{job}_{bench.Id}")!.GlobalPosition.Y;
        Require(Row("produce") < Row("haul"), "A worker put on a bench must list Produce before Haul.");
        var held = await HoldOver(await At(OnPage("grip_0")!), await AtFoot(Named($"drop_haul_{bench.Id}")!));
        Require(OnPage("drop_mark") is { Visible: true } mark && mark.GlobalPosition.Y > Row("haul") && OnPage("lifted") != null,
            "A job dragged by its grip must follow the mouse and mark where it would land.");
        await LetGo(held);
        await Until(() => OnPage("lifted") == null && Named($"drop_haul_{bench.Id}") != null && Row("haul") < Row("produce"), "the produce job landing below the haul job", 2);
        await CloseWorkerPage(bench, worker);
    }

    private async Task CheckWorkerPageFollowsItsJobs() {
        await CloseWithEsc();
        var forge = Hosted.Add(ThingKind.Reinforced, world.Player + new Vector2(-2, 0));
        var worker = AddWorker(Hosted, world.Player + Vector2.One); Hosted.Assign(worker, forge);
        await KeyStroke(Key.H); await Click(Named($"crew_{worker.Id}")!);
        string drop = $"drop_{((Duty)worker.Jobs[0]).Job.Id()}_{forge.Id}";
        await Click(Named(drop)!);
        await Until(() => Named(drop) == null, "the worker's page dropping the job taken away", 2);
        Hosted.Assign(worker, forge);
        await Until(() => Named(drop) != null, "the worker's page showing a job given elsewhere", 2);
        await Click(FindButton(panel, "Clear jobs")!);
        await Until(() => Named(drop) == null, "the worker's page clearing its jobs", 2);
        await Click(FindButton(panel, "Dismiss")!);
        await Until(() => Named($"crew_{worker.Id}") == null, "the crew page dropping the dismissed worker", 2);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == forge || t.Kind == ThingKind.Grave);
        Settle();
    }
}
