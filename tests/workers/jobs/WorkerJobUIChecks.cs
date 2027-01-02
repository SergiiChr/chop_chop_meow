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
        await TestClean(CheckAClickRightAfterThePageIsDrawnAgainTicksTheWorker);
        await TestClean(CheckBothWorkerListsFollowAvailability);
        await TestClean(CheckBothWorkerListsFollowAHeldHaulLoad);
    }

    private async Task CheckWorkerAssignmentFitsAndScrollsToTheLastWorker() {
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        var crew = Enumerable.Range(0, 32).Select(i => AddWorker(Hosted, world.Player + new Vector2(4 + i % 8, 4 + i / 8))).ToArray();
        var last = crew[^1];
        await OpenWorkerAssignment(bench, JobKind.Produce, last);
        var haulAt = Named("job_haul")!.GetGlobalRect();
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
        Require(Named("job_haul")!.GetGlobalRect() == haulAt && panel.Workers.GetGlobalRect().Encloses(haulAt),
            "Haul must stay in view below the scrollable Produce worker list.");
        // Click the visible row directly so the check cannot silently scroll it into view itself.
        await Click(tick.GetGlobalTransformWithCanvas() * (tick.Size / 2));
        await Until(() => World.HasDuty(last, bench.Id, JobKind.Produce), "the last worker being assigned to Produce", 2);
        await Click("worker_window_close");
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
        // Off-shift workers with assignments are ordered by job count, even when their stations have no materials.
        foreach (var worker in new[] { busy, first, free, second }) worker.MedicalLeaveReturnDay = Hosted.Day + 1;
        Hosted.SetDuty(busy, chest, JobKind.Haul, true);
        Hosted.SetDuty(busy, bench, JobKind.Haul, true);
        Hosted.SetDuty(first, bench, JobKind.Produce, true);
        Hosted.SetDuty(second, chest, JobKind.Haul, true);
        Hosted.SetDuty(second, bench, JobKind.Haul, true);
        WorkerSteps.GroupHauls(Hosted, second, chest, bench);
        await OpenWorkerAssignment(bench, JobKind.Haul, second);
        Require(WorkersInOrder("duty", free, first, second, busy),
            "The free worker must be first, followed by the worker with one job and the one with a haul group in crew order. The worker with two jobs must be last.");
        var (_, at) = await At($"duty_{free.Id}");
        await HoldOver(at, at);
        try {
            Hosted.SetDuty(busy, bench, JobKind.Haul, false);
            await Until(() => Named("job_haul") is Button haul && HasLabel(haul, "1"), "the open window showing that the busy worker lost Haul", 2);
        } finally { await LetGo(at); }
        await Until(() => World.HasDuty(free, bench.Id, JobKind.Haul), "the checkbox still assigning Haul after another worker's job changed mid-click", 2);
        await Until(() => WorkersInOrder("duty", busy, first, free, second), "the open list showing the four workers in crew order once all have one job", 2);
        await CloseWorkerAssignment(bench, [busy, first, free, second]);
        RemoveThings(Hosted, t => t == chest); Settle();
    }

    private async Task CheckBothWorkerListsFollowAvailability() {
        var at = Hosted.Player;
        var bench = WorkerSteps.Bench(Hosted, at + new Vector2(-2, 0), "wood_parts", "stone_chisel");
        var secondBench = WorkerSteps.Bench(Hosted, at + new Vector2(4, 2), "wood_parts", "stone_chisel");
        var anvil = Hosted.Add(ThingKind.Anvil, at + new Vector2(3, -4));
        var post = Hosted.Add(ThingKind.Signpost, at + new Vector2(-6, 3));
        var working = AddWorker(Hosted, bench.Pos + Vector2.Down * 1.4f);
        var blockedPair = AddWorker(Hosted, secondBench.Pos + Vector2.Down * 1.4f);
        var runner = AddWorker(Hosted, post.Pos + Vector2.One);
        var offShift = AddWorker(Hosted, at + new Vector2(4, 4));
        var blockedSingle = AddWorker(Hosted, at + new Vector2(4, 5));
        var idle = AddWorker(Hosted, at + new Vector2(4, 6));
        var crew = new[] { working, blockedPair, runner, offShift, blockedSingle, idle };
        offShift.MedicalLeaveReturnDay = Hosted.Day + 2;
        offShift.Passage = Passage.Town;
        Hosted.SetDuty(working, anvil, JobKind.Produce, true);
        Hosted.SetDuty(working, bench, JobKind.Produce, true);
        bench.Inventory.Add("wood", 32);
        Hosted.SetDuty(blockedPair, secondBench, JobKind.Produce, true);
        Hosted.SetDuty(blockedPair, anvil, JobKind.Produce, true);
        Hosted.SetDuty(runner, post, JobKind.Deliveries, true);
        Hosted.SetDuty(offShift, bench, JobKind.Haul, true);
        Hosted.SetDuty(offShift, secondBench, JobKind.Haul, true);
        WorkerSteps.GroupHauls(Hosted, offShift, bench, secondBench);
        Hosted.SetDuty(blockedSingle, anvil, JobKind.Produce, true);

        float before = Hosted.Time;
        float startOfDay = before - Hosted.DayPhase * Hosted.Data.DaySeconds;
        SkipClock(Hosted, startOfDay + Hosted.Data.DaySeconds / 8 - before);
        try {
            await KeyStroke(Key.H);
            await Until(() => WorkersInOrder("crew", idle, blockedPair, runner, blockedSingle, offShift, working),
                "Your crew showing idle first, then blocked workers in crew order, then the off-shift and working workers by job count", 3);
            await Click($"crew_{offShift.Id}");
            var (_, atCard) = await At($"crew_{idle.Id}");
            await HoldOver(atCard, atCard);
            try {
                secondBench.Inventory.Add("wood", 32);
                Require(Hosted.FetchPrices(post), "The trading post must be able to send its worker to the ferry.");
                await Until(() => Shown(secondBench).Processing, "the second bench starting work while the crew card is held", 3);
                await Until(() => world.Workers.Any(w => w.Id == runner.Id && w.Passage != Passage.None && w.Errand != PriceErrand.None),
                    "the worker setting off for the ferry while the crew card is held", 3);
                Require(WorkersInOrder("crew", idle, blockedPair, runner, blockedSingle, offShift, working),
                    "The crew cards must stay in place while a click is underway.");
            } finally { await LetGo(atCard); }
            await Until(() => WorkersInOrder("crew", idle, blockedSingle, runner, offShift, working, blockedPair),
                "Your crew moving the worker travelling to the ferry and the newly working worker out of the blocked group", 3);
            Require(ShownPage() == "Your crew" && ui.FindChildren("*", "Label", true, false).OfType<Label>()
                .Any(label => label.IsVisibleInTree() && label.Text == idle.Name && label.GetGlobalRect().End.X <= panel.Position.X),
                "The held crew card must open the same worker's page and keep it open when the cards move.");

            await OpenWorkerAssignment(bench, JobKind.Haul, idle);
            Require(WorkersInOrder("duty", idle, blockedSingle, runner, offShift, working, blockedPair),
                "The station must use the same availability order as Your crew.");
            var (_, atTick) = await At($"duty_{idle.Id}");
            await HoldOver(atTick, atTick);
            try {
                float lunch = (Hosted.Data.LunchHour - 6 + .25f) / 24;
                SkipClock(Hosted, startOfDay + lunch * Hosted.Data.DaySeconds - Hosted.Time);
                await Until(() => world.Lunch, "lunch reaching the assignment window while the checkbox is held", 3);
                Require(WorkersInOrder("duty", idle, blockedSingle, runner, offShift, working, blockedPair),
                    "The station checkboxes must stay in place while a click is underway.");
            } finally { await LetGo(atTick); }
            await Until(() => World.HasDuty(idle, bench.Id, JobKind.Haul), "the held checkbox assigning the same worker at lunch", 3);
            await Until(() => WorkersInOrder("duty", runner, offShift, blockedSingle, idle, working, blockedPair),
                "the open assignment window treating every worker at lunch as off-shift and sorting ties in crew order", 3);
        } finally {
            await CloseWorkerAssignment(bench, crew);
            RemoveThings(Hosted, t => t == secondBench || t == anvil || t == post);
            SkipClock(Hosted, before - Hosted.Time);
            Settle();
        }
    }

    private async Task CheckBothWorkerListsFollowAHeldHaulLoad() {
        var at = Hosted.Player;
        var anvil = Hosted.Add(ThingKind.Anvil, at + new Vector2(-2, 0));
        anvil.Repair = new RepairWork { SecondsLeft = 60 };
        var chest = Hosted.Add(ThingKind.Chest, at + new Vector2(5, 2));
        Hosted.SetFilter(chest, "wood", false, true);
        var repairer = AddWorker(Hosted, anvil.Pos + Vector2.Down);
        repairer.Tool = "steel_hammer";
        var hauler = AddWorker(Hosted, at + Vector2.One);
        var idle = AddWorker(Hosted, at + Vector2.Down * 2);
        Hosted.SetDuty(repairer, anvil, JobKind.Repair, true);
        Hosted.SetDuty(hauler, anvil, JobKind.Haul, true);
        float before = Hosted.Time;
        SkipClock(Hosted, (.15f - Hosted.DayPhase) * Hosted.Data.DaySeconds);
        try {
            await KeyStroke(Key.H);
            await Until(() => repairer.WorkState == WorkerWorkState.Repairing, "the first worker actively repairing", 3);
            hauler.Bag.Add("wood", Worker.BagStack);
            hauler.Destination = chest.Id;
            Hosted.Hold(hauler.Bag, 0, Worker.BagStack);
            await Until(() => world.Held is { Count: Worker.BagStack } && hauler.Status == "Waiting for the player to let go",
                "the player holding all the hauler's Wood", 3);
            await Until(() => WorkersInOrder("crew", idle, hauler, repairer), "Your crew placing the blocked hauler above the repairer", 3);
            Hosted.Release();
            await Until(() => WorkersInOrder("crew", idle, repairer, hauler), "Your crew returning the hauler to crew order while carrying the Wood", 3);
            await Until(() => chest.Inventory["wood"] == Worker.BagStack, "the released Wood arriving in storage", 5);

            await OpenWorkerAssignment(anvil, JobKind.Haul, hauler);
            hauler.Pos = at + Vector2.One;
            hauler.Bag.Add("wood", Worker.BagStack);
            hauler.Destination = chest.Id;
            Hosted.Hold(hauler.Bag, 0, Worker.BagStack);
            await Until(() => world.Held is { Count: Worker.BagStack } && hauler.Status == "Waiting for the player to let go",
                "the player holding the whole load with Haul open", 3);
            await Until(() => WorkersInOrder("duty", idle, hauler, repairer), "the open Haul list placing the blocked hauler above the repairer", 3);
            Hosted.Hold(hauler.Bag, 0, Worker.BagStack - 1);
            await Until(() => world.Held is { Count: Worker.BagStack - 1 } && WorkersInOrder("duty", idle, repairer, hauler),
                "the open Haul list returning the hauler to crew order while one unit is free to deliver", 3);
            await Until(() => chest.Inventory["wood"] == Worker.BagStack + 1, "the hauler delivering the one free Wood", 5);
            await Until(() => WorkersInOrder("duty", idle, hauler, repairer), "the open Haul list moving the hauler back up when the rest is held", 3);
        } finally {
            Hosted.Release();
            repairer.Tool = "";
            hauler.Bag.Remove("wood", Worker.BagStack);
            await CloseWorkerAssignment(anvil, [repairer, hauler, idle]);
            RemoveThings(Hosted, t => t == chest);
            SkipClock(Hosted, before - Hosted.Time);
            Settle();
        }
    }

    private async Task CheckWorkerAssignmentSearchFiltersByName() {
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        var workerSpot = world.Player + new Vector2(4, 4);
        var bramble = AddWorker(Hosted, workerSpot); bramble.Name = "Bramble";
        var amber = AddWorker(Hosted, workerSpot); amber.Name = "Amber";
        var rowan = AddWorker(Hosted, workerSpot); rowan.Name = "Rowan";
        Hosted.SetDuty(bramble, bench, JobKind.Produce, true);
        Hosted.SetRecipe(bench, "wood_parts");
        await OpenWorkerAssignment(bench, JobKind.Haul, rowan);
        var fullCrew = VisibleWorkerRows().ToArray();
        await Click("worker_search");
        var stood = world.Player;
        await Holding(Key.D, async () => await Frames(6));
        await KeyStroke(Key.B);
        Require(world.Player.IsEqualApprox(stood) && panel.Page == Page.Inspect, "Typing in the worker search must leave the player still and the inspect page open.");
        await Type("MB");
        await Until(() => VisibleWorkerRows().SequenceEqual([amber.Name, bramble.Name]),
            "a case-insensitive match inside each name, keeping the workers sorted by job count", 2);
        await KeyStroke(Key.Left);
        Hosted.SetRecipe(bench, "crate");
        await Until(() => Named("output_crate") is { Visible: true }, "the bench displaying the crate recipe", 2);
        await Type("X");
        await Until(() => OnPage("worker_search") is LineEdit { Text: "MXB" } && !VisibleWorkerRows().Any() && panel.Workers.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(label => label.IsVisibleInTree() && label.Text == "No workers match."), "the empty search result", 2);
        await ClearWorkerSearch();
        await Until(() => VisibleWorkerRows().SequenceEqual(fullCrew), "the full sorted crew returning after clearing the search", 2);
        await Click("worker_search");
        await Type("MB");
        await Until(() => VisibleWorkerRows().SequenceEqual([amber.Name, bramble.Name]), "the two matching workers", 2);
        await Click($"duty_{bramble.Id}");
        await Until(() => World.HasDuty(bramble, bench.Id, JobKind.Haul), "assigning Haul to a worker found by name", 2);
        await Click("worker_window_close");
        await CloseWorkerAssignment(bench, [bramble, amber, rowan]);
    }

    private async Task CheckAClickRightAfterThePageIsDrawnAgainTicksTheWorker() {
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        var worker = AddWorker(Hosted, world.Player + new Vector2(4, 4));
        await OpenWorkerAssignment(bench, JobKind.Haul, worker);
        var (tick, at) = await At($"duty_{worker.Id}");
        // The panel fits its lists once a frame, before timers run. A page drawn again from a timer takes the click before the next fit.
        await Seconds(0);
        panel.FindChildren("*", "", true, false).OfType<PagePanel>().Single(page => page.IsVisibleInTree()).Redraw();
        await Press(tick, at, alt: false);
        await Until(() => World.HasDuty(worker, bench.Id, JobKind.Haul), "the click on the redrawn list assigning Haul", 2);
        await CloseWorkerAssignment(bench, [worker]);
    }

    private async Task CheckWorkerPageShowsWhatEachPlaceIsSetToMake() {
        var (bench, worker) = await OpenBenchWorkerPage();
        Texture2D? Made() => OnPage($"made_{bench.Id}") is { Visible: true } cup ? cup.GetChild<TextureRect>(0).Texture : null;
        await Until(() => Made() == Icons.Of("wood_parts"), "the bench's jobs showing Wood parts", 2);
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
        await KeyStroke(Key.H); await Click($"crew_{worker.Id}");
        string drop = $"drop_{((Duty)worker.Jobs[0]).Job.Id()}_{forge.Id}";
        await Click(drop);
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
