using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunCokeFurnaceUIChecks() {
        await TestClean(CheckTheFurnaceShowsTheWarningBeforeAJobAndLetsThePlayerRefill);
    }

    private async Task CheckTheFurnaceShowsTheWarningBeforeAJobAndLetsThePlayerRefill() {
        var home = world.Player;
        var furnace = Furnace(Hosted, CastingOutcome.Sound);
        furnace.Inventory.Add("steel_bar", 6);
        furnace.Inventory.Add("coke", 1);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill) + Vector2.Left * 1.3f);
        await ClickOn(furnace);
        await OpenWorkers();
        var warning = await Until(() => OnPage("worker_safety_warning"), c => c?.Size.Y > 0, "the Industrial coke furnace worker warning", 3);
        Require(warning != null && warning.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(label => label.Text.Contains("burn anyone nearby")), "The warning should explain the risk to bystanders.");
        Require(warning!.GetGlobalRect().End.Y <= Named("job_operate_coke_furnace")!.GetGlobalRect().Position.Y
            && warning.GetGlobalRect().End.Y <= Named("job_haul")!.GetGlobalRect().Position.Y, "The warning should be above Work and Haul.");
        await Click("workers");
        await Click("operate_coke_furnace");
        await Until(() => world.Find(furnace.Id) is { Casting: { Phase: CastingPhase.Refilling, Worker: false }, Progress: > 0 },
            "the window receiving the player's refill progress", 4);
        await Until(() => world.Find(furnace.Id)?.Casting is { Phase: CastingPhase.Melting },
            "the window showing the charge has started melting", 5);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == furnace);
        await WarpAndWait(home);
    }
}
