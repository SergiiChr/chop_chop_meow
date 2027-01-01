using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunCokeFurnaceUIChecks() {
        await TestClean(CheckHoldingSpaceFillsTheGaugeAndReleasingInGreenPoursOneBeam);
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
        await Until(() => world.Find(furnace.Id) is { Casting: { Phase: CastingPhase.Refilling or CastingPhase.Dropping, Worker: false }, Progress: > 0 },
            "the window receiving the player's refill progress", 4);
        await Until(() => world.Find(furnace.Id)?.Casting is { Phase: CastingPhase.Heating },
            "the window showing the pot has started heating", 5);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == furnace);
        await WarpAndWait(home);
    }

    private async Task CheckHoldingSpaceFillsTheGaugeAndReleasingInGreenPoursOneBeam() {
        var home = world.Player;
        var furnace = Furnace(Hosted, CastingOutcome.Spill);
        furnace.PotBars = 12;
        furnace.Heat = World.SteelHeat;
        furnace.MeltSeconds = 2;
        furnace.CokeSeconds = 60;
        furnace.Casting = new(CastingPhase.Molten);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour));
        await ClickOn(furnace);
        await Until(() => OnPage("pour_gauge") is Godot.Range { Visible: true }, "the pour gauge", 3);
        await Holding(Key.Space, () => Until(() => OnPage("pour_gauge") is Godot.Range { Value: >= IndustrialCokeFurnace.GreenStart and <= IndustrialCokeFurnace.GreenEnd },
            "the fill reaching the green zone", 5));
        await Until(() => world.ThingsOf(ThingKind.SteelBeam).Count == 1 && world.Find(furnace.Id)?.PotBars == 6,
            "one Steel beam and six bars left in the pot", 6);
        Require(furnace.PotBars == 6 && furnace.Inventory["steel_waste"] == 0,
            "The host should use the player's release time and keep the rest of the pot.");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == furnace || t.Kind == ThingKind.SteelBeam && t.Pos == IndustrialCokeFurnace.OutputAt(furnace));
        await WarpAndWait(home);
    }
}
