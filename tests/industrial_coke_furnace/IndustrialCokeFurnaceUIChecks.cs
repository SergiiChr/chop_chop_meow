using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunCokeFurnaceUIChecks() {
        await TestClean(CheckChangingMoldsKeepsThePreviousCastingAvailable);
        await TestClean(CheckTheFurnaceKeepsTheMoldAboveSeparateRefillCraftAndFuelControls);
        await TestClean(CheckThePotMeltsIndependentlyOfTheFireAndThePour);
        await TestClean(CheckHoldingCraftCastsUntilReleasedOutsideTheButton);
        await TestClean(CheckHoldingSpaceFillsTheGaugeAndReleasingInGreenPoursOneBeam);
        await TestClean(CheckTheFurnaceShowsTheWarningBeforeAJobAndLetsThePlayerRefill);
    }

    private async Task CheckChangingMoldsKeepsThePreviousCastingAvailable() {
        var home = world.Player;
        var furnace = Furnace(Hosted, CastingOutcome.Sound);
        furnace.Inventory.Add(SteamEngines.Cylinder, 1);
        furnace.PotBars = 2;
        furnace.Heat = World.SteelHeat;
        furnace.MeltSeconds = 2;
        furnace.CokeSeconds = 60;
        furnace.Casting = new(CastingPhase.Molten);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour));
        await ClickOn(furnace);
        await Click("craft_steam_flywheel");
        await Until(() => Shown(furnace).CastingMold == SteamEngines.Flywheel && OnPage("output_steam_flywheel") != null,
            "the window showing the selected Steam flywheel mold and its output", 3);
        await Click("recipe_details_close");
        Require(OnPage("output_steam_cylinder")?.IsVisibleInTree() == true && HasLabel(panel, "×2")
            && HasLabel(panel, "2/18") && OnPage("craft_button") is Button { Disabled: false },
            "The earlier cylinder should stay accessible while two molten bars are ready to fill the flywheel mold.");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == furnace);
        await WarpAndWait(home);
    }

    private async Task CheckThePotMeltsIndependentlyOfTheFireAndThePour() {
        var home = world.Player;
        var furnace = Furnace(Hosted, CastingOutcome.Sound);
        furnace.Inventory.Add("coke", 1);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour));
        await ClickOn(furnace);
        await Until(() => OnPage("pour_gauge") is Godot.Range { Visible: true, Value: 0 }, "the empty casting bar even before loading", 2);
        Require(HasLabel(panel, "Hold the craft button or Space to cast") && HasLabel(panel, "×6")
            && OnPage("pot_stock") is Label { Text: "0/18" } amount && amount.GetGlobalRect().End.Y < OnPage("craft_steel_beam")!.GetGlobalRect().Position.Y,
            "The cast instruction, recipe cost and pot fill above the recipe should be visible from the start.");
        Require(OnPage("fuel_remaining") is ProgressBar { Value: 0 } bar && OnPage("fire_remaining") is Label { Text: "0 s" } time
            && time.GetGlobalRect().End.Y <= bar.GetGlobalRect().Position.Y, "Unlit fuel must show zero seconds above an empty fuel bar.");
        furnace.PotBars = furnace.UnmeltedBars = 9;
        furnace.Heat = World.SteelHeat;
        furnace.CokeSeconds = 3;
        furnace.Casting = new(CastingPhase.Melting);
        await Until(() => OnPage("progress") is ProgressBar { Value: > 0 and < 1 } && OnPage("pot_level") is Godot.Range { Ratio: .5 }
            && HasLabel(panel, "9/18") && OnPage("fuel_remaining") is ProgressBar { Value: > 0 and <= .05 }, "half a pot melting on the last seconds of Coke", 3);
        await Until(() => OnPage("fuel_remaining") is ProgressBar { Value: > .95 } && HasLabel(panel, "60 s"),
            "the next Coke refilling the fuel bar", 4);
        Require(OnPage("progress") is ProgressBar { Value: 1 } && OnPage("pour_gauge") is Godot.Range { Value: 0 },
            "The melt should be complete before the pour starts.");
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == furnace);
        await WarpAndWait(home);
    }

    private async Task CheckHoldingCraftCastsUntilReleasedOutsideTheButton() {
        var home = world.Player;
        var furnace = Furnace(Hosted, CastingOutcome.Sound);
        furnace.PotBars = 12;
        furnace.Heat = World.SteelHeat;
        furnace.MeltSeconds = 2;
        furnace.CokeSeconds = 60;
        furnace.Casting = new(CastingPhase.Molten);
        await WarpAndWait(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour) + Vector2.Right * .85f);
        await ClickOn(furnace);
        var (_, at) = await At("craft_button");
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Position = at, GlobalPosition = at, Pressed = true });
        await Until(() => OnPage("pour_gauge") is Godot.Range { Value: > .1 }, "holding Craft to walk to the tap and start casting", 5);
        var away = at + Vector2.Down * 70;
        Input.ParseInputEvent(new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left, Position = away, GlobalPosition = away, Relative = away - at });
        await Until(() => OnPage("pour_gauge") is Godot.Range { Value: >= .47 and <= .59 }, "the green zone with Craft held", 4);
        Require(OnPage("progress") is ProgressBar { Value: 1 }, "Pouring must not move the melting bar.");
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = away, GlobalPosition = away, Pressed = false });
        await Until(() => world.ThingsOf(ThingKind.SteelBeam).Count == 1 && Shown(furnace).PotBars == 6, "releasing Craft in green to cast one beam without a spill", 6);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == furnace || t.Kind == ThingKind.SteelBeam && t.Pos == IndustrialCokeFurnace.OutputAt(furnace));
        await WarpAndWait(home);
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
        int before = sounds.Played;
        await Click("refill_furnace");
        await Until(() => world.Find(furnace.Id) is { Casting: { Phase: CastingPhase.Refilling or CastingPhase.Dropping, Worker: false }, Progress: > 0 },
            "the window receiving the player's refill progress", 4);
        await Until(() => sounds.Heard(IndustrialCokeFurnace.IngotClink, before), "the ingots clinking as they land in the pot", 4);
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
        Require(furnace.PotBars == 12 && furnace.Casting?.Phase == CastingPhase.Molten, "Releasing Craft on the walk must leave the tap shut.");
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
