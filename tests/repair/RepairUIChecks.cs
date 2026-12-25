using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunRepairUIChecks() {
        await TestClean(() => CheckRepairHasOneAssignmentButton(ThingKind.StrawBed));
        await TestClean(() => CheckRepairHasOneAssignmentButton(ThingKind.Anvil));
    }

    private async Task CheckRepairHasOneAssignmentButton(ThingKind kind) {
        var place = Hosted.Add(kind, ClearSpotNearby(height: .2f));
        await ClickOn(place);
        place.Repair = new RepairWork { SecondsLeft = 4 };
        await Until(() => HasLabel(panel, "Needs repair"), "the open page showing the new repair", 2);
        Require(panel.FindChildren("*", "Button", true, false).OfType<Button>().Count(b => b.TooltipText == "Worker assignment") == 1,
            $"The {kind} with repair work must show exactly one hard hat button.");
        await OpenWorkers();
        Require(OnPage("job_repair") is Button, $"The {kind} must offer Repair from its Worker assignment window.");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == place);
    }
}
