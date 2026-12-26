using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunCokeOvenUIChecks() {
        await TestClean(CheckTheOvenWarnsBeforeAssignmentAndThePlayerCanLoadIt);
        await TestClean(CheckMetalworkingShowsTheListingThenLetsThePlayerReadTheDeliveredBook);
    }

    private async Task CheckTheOvenWarnsBeforeAssignmentAndThePlayerCanLoadIt() {
        var home = world.Player;
        var oven = Hosted.Add(ThingKind.BeehiveCokeOven, home + Vector2.Left * 3);
        Give(Hosted, "coal", 4);
        await WarpAndWait(BeehiveCokeOven.Stand(oven));
        await ClickOn(oven);
        await OpenWorkers();
        var warning = await Until(() => OnPage("worker_safety_warning"), c => c?.Size.Y > 0, "the oven's worker warning", 2);
        Require(warning != null && warning.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(label => label.Text.Contains("slip through the loading hatch and die")),
            "The oven's warning should say that an ordinary worker can die in the hatch.");
        var bottom = warning!.GetGlobalRect().End.Y;
        Require(bottom <= Named("job_load_coke_oven")!.GetGlobalRect().Position.Y &&
            bottom <= Named("job_haul")!.GetGlobalRect().Position.Y, "The warning should be visible above Work and Haul.");
        await Click("workers");
        await KeyStroke(Key.Tab);
        await Until(() => bag.Visible, "the backpack drawer", 3);

        await Holding(Key.Shift, async () => await Click(await ShownBagCellOf("coal")));
        await Until(() => oven.Inventory["coal"] == 4, "all four Coal waiting at the steps", 3);
        await Click("load_coke_oven");
        await Until(() => world.Find(oven.Id)?.CokeOvenLoading is { Worker: false, Progress: > 0 },
            "the window receiving the player's hatch-loading action", 4);
        await Until(() => world.Find(oven.Id)?.Processing == true, "the batch running after the player loads it", 8);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == oven);
        await WarpAndWait(home);
    }
    private async Task CheckMetalworkingShowsTheListingThenLetsThePlayerReadTheDeliveredBook() {
        const string book = Schematics.MetalworkingBook;
        var forgetMaterials = TemporarilyDiscover(Hosted, "stone_brick", "iron_bar");
        Settle();
        await CheckOvenPlanInRecipeMap(known: false);
        var post = Hosted.Add(ThingKind.Signpost, world.Player + Vector2.Right * 1.4f);
        Hosted.Schematics.ReachTimberLimit();
        Settle();
        await KeyStroke(Key.Escape);
        await Click(FindButton(menu, "Metalworking")!);
        var details = menu.GoalDetails;
        Require(HasLabel(details, "○  Buy the book") && details.FindChild("metalworking_read", true, false) is Label { Visible: false },
            "The new Metalworking goal should start with Buy the book.");
        await Click((Button)details.FindChild("metalworking_schematics", true, false));
        await Until(() => panel.Selection.Thing == post.Id && Named("buy_metalworking_book") is { } buy && buy.IsVisibleInTree(),
            "the goal opening the Trading post on its Metalworking book listing", 3);
        await CloseWithEsc();

        TemporarilyDiscover(Hosted, book);
        Give(Hosted, book);
        Settle();
        await KeyStroke(Key.Escape);
        await Click(FindButton(menu, "Metalworking")!);
        Require(HasLabel(details, "✓  Buy the book") && HasLabel(details, "○  Read the book"),
            "Delivery should keep the purchase visible and reveal Read the book.");
        await Click((Button)details.FindChild("read_metalworking_book", true, false));
        await Until(() => world.Construction.PlanKnown(ThingKind.BeehiveCokeOven),
            "one read unlocking the oven plan", 4);
        await KeyStroke(Key.Escape);
        await Click(FindButton(menu, "Metalworking")!);
        Require(HasLabel(details, "✓  Read the book") && HasLabel(details, "○  Build a Beehive coke oven"),
            "The Goal Log should keep the checked reading step and show the first build.");
        await KeyStroke(Key.Escape);
        await KeyStroke(Key.Escape);
        await CheckOvenPlanInRecipeMap(known: true);
        forgetMaterials();
        RemoveThings(Hosted, t => t == post);
    }

    private async Task CheckOvenPlanInRecipeMap(bool known) {
        string oven = ThingKind.BeehiveCokeOven.Id();
        await OpenRecipeMap();
        await Click(RecipeMapCard("stone_brick"), alt: true);
        await ItemTreeShows("stone_brick");
        Require(ItemTreeCard(oven) is MapItemLink plan && plan.Shown == known,
            "The Stone brick item tree must show the oven's name and icon only once Metalworking is read.");
        await Click(ItemTreeCard(oven)!);
        var details = recipeMap.FindChild("map_details", true, false);
        Require(recipeMap.Chosen == oven && (known
            ? HasLabel(details, "Beehive coke oven") && HasLabel(details, "Not built yet")
                && HasLabel(details, "24 Stone brick") && HasLabel(details, "4 Iron bar")
            : HasLabel(details, "Discover this item to see its details.") && !HasLabel(details, "Not built yet")),
            "The map should hide the locked plan's details and show the complete build cost after reading.");
        await KeyStroke(Key.Escape);
    }

}
