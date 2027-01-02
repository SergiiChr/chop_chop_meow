using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunCokeFurnaceUIChecks() {
        await TestClean(CheckTheFurnaceKeepsTheMoldAboveSeparateRefillCraftAndFuelControls);
        await TestClean(CheckHoldingSpaceFillsTheGaugeAndReleasingInGreenPoursOneBeam);
        await TestClean(CheckTheFurnaceShowsTheWarningBeforeAJobAndLetsThePlayerRefill);
    }

    private async Task CheckTheFurnaceKeepsTheMoldAboveSeparateRefillCraftAndFuelControls() {
        var home = world.Player;
        var furnace = Furnace(Hosted, CastingOutcome.Sound);
        furnace.Inventory.Add("steel_bar", 6);
        furnace.Inventory.Add("coke", 1);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill));
        await ClickOn(furnace);
        var mold = await Until(() => OnPage("craft_steel_beam"), c => c?.Size.Y > 0, "the selected Steel beam mold on the recipe board", 3);
        var input = OnPage("input_steel_bar")!.GetGlobalRect();
        var craft = OnPage("craft_button") as Button;
        var refill = OnPage("refill_furnace") as Button;
        Require(craft is { Icon: not null, Disabled: true } && refill is { Icon: not null, Text: "", Disabled: false },
            "The cold furnace should offer a separate refill icon and keep the Craft button in place.");
        var load = refill!.GetGlobalRect();
        Require(mold!.GetGlobalRect().End.Y < load.Position.Y && load.End.Y < input.Position.Y
            && input.Position.X < load.GetCenter().X && load.GetCenter().X < input.End.X,
            "The mold belongs above the work row and the refill icon directly above the Steel bars.");
        var fuel = OnPage("input_coke")!.GetGlobalRect();
        Require(fuel.Position.Y > OnPage("progress")!.GetGlobalRect().End.Y && fuel.Position.X > input.End.X,
            "Coke belongs in the fuel row below progress.");
        Require(OnPage("heat") is HeatDial && OnPage("heat")!.GetGlobalRect().Position.Y > fuel.End.Y,
            "The heat dial belongs below the work row.");
        await Click("craft_steel_beam");
        await Until(() => panel.Details.Shown != null, "the selected mold opening its recipe details", 3);
        Require(!panel.Details.Shown!.FindChildren("*", "Label", true, false).OfType<Label>().Any(label => label.Text.StartsWith("you have "))
            && mold.FindChild("product", true, false) is TextureRect { Modulate.A: 1 },
            "Six bars in the input slot should satisfy the mold even with an empty backpack.");
        await Click("recipe_details_close");
        await MeasurePanelRefreshAllocations([("Industrial coke furnace", () => panel.Select(Shown(furnace)))]);
        RemoveThings(Hosted, t => t == furnace);
        await WarpAndWait(home);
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
        await Click("refill_furnace");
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
        furnace.Inventory.Add("steel_bar", 1);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour) + Vector2.Right * .85f);
        await ClickOn(furnace);
        await Until(() => OnPage("pour_gauge") is Godot.Range { Visible: true }, "the pour gauge", 3);
        Require(OnPage("craft_steel_beam")!.FindChild("product", true, false) is TextureRect { Modulate.A: 1 },
            "The card must also count the bars already melted in the pot.");
        Require(OnPage("refill_furnace") is Button { Disabled: false } && OnPage("craft_button") is Button { Disabled: false },
            "The player may top up or use Craft to walk to the tap.");
        await Click("craft_button");
        await Until(() => world.CokeFurnace.AtStand(Shown(furnace), CastingAction.Pour), "Craft walking the player to the tap", 5);
        Require(furnace.PotBars == 12 && furnace.Casting?.Phase == CastingPhase.Molten, "Craft must leave the tap shut until Space is held.");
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
