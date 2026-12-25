using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunWorkerSafetyUIChecks() {
        await TestClean(CheckStationWarningShowsBeforeAnyJobIsChosen);
    }

    private async Task CheckStationWarningShowsBeforeAnyJobIsChosen() {
        var anvil = Hosted.Add(ThingKind.Anvil, world.Player + new Vector2(-2, 0));
        // Fixture warning only: the normal Anvil is not a risky station.
        var safety = world.WorkerSafety;
        safety.RegisterWarning(anvil.Kind, new("A loose piece can strike a worker.", "A Skilled operator secures the piece."));
        try {
            await ClickOn(anvil);
            await OpenWorkers();
            var warning = await Until(() => OnPage("worker_safety_warning"), c => c?.Size.Y > 0, "the safety warning being laid out", seconds: 2);
            Require(warning != null && warning.FindChildren("*", "Label", true, false).OfType<Label>().Select(label => label.Text).SequenceEqual(
                ["Safety warning", "A loose piece can strike a worker.", "A Skilled operator secures the piece."]),
                "The assignment window must show both the risk and the protection Skilled operators provide.");
            Require(Named("job_produce")!.FindChildren("*", "Label", true, false).OfType<Label>().Any(label => label.Text == "Work"),
                "The risky station must label its operating job Work.");
            var bottom = warning.GetGlobalRect().End.Y;
            Require(bottom <= OnPage("producing")!.GetGlobalRect().Position.Y && bottom <= Named("job_produce")!.GetGlobalRect().Position.Y &&
                bottom <= Named("job_haul")!.GetGlobalRect().Position.Y, "The warning must appear above the recipe and both jobs.");
            await Click("job_haul");
            await Until(() => OnPage("worker_safety_warning") is { } c && c.IsVisibleInTree() && OnPage("worker_search") != null,
                "the warning remaining visible while Haul is open", 2);
            await CloseWithEsc();
        } finally { safety.UnregisterWarning(anvil.Kind); }
        await ClickOn(anvil);
        await OpenWorkers();
        Require(OnPage("worker_safety_warning") == null, "The Anvil must open its usual assignment window once the fixture warning is removed.");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == anvil);
    }
}
