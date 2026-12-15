using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The recipe cards' contents fit both with and without the tools to make them.</summary>
    private async Task RunRecipeCardUIChecks() {
        await TestClean(CheckHandRecipeCardsFit);
        foreach (var kind in RecipeBoardRecipes.Select(pair => pair.Recipe.Station!.Value).Distinct())
            await TestClean(() => CheckStationRecipeCardsFit(kind), name: $"{nameof(CheckStationRecipeCardsFit)}({kind})");
    }

    private async Task CheckHandRecipeCardsFit() {
        EmptyBackpack(Hosted);
        await KeyStroke(Key.C);
        await WaitForRecipeCardLayout(world.HandRecipes);
        Require(panel.Page == Page.Craft, "C must open the hand recipe cards.");
        RequireRecipeCardsFit(world.HandRecipes);
        foreach (string tool in new[] { "steel_chisel", "mortar" }) Give(Hosted, tool);
        await Until(() => world.Backpack["steel_chisel"] == 1 && world.Backpack["mortar"] == 1, "the crafting tools reaching the backpack", 2);
        await WaitForRecipeCardLayout(world.HandRecipes);
        RequireRecipeCardsFit(world.HandRecipes);
        EmptyBackpack(Hosted); await CloseWithEsc();
    }

    private async Task CheckStationRecipeCardsFit(ThingKind kind) {
        EmptyBackpack(Hosted);
        var station = Hosted.Add(kind, Hosted.Player + new Vector2(1, 0));
        await ClickOn(station);
        await Until(() => Shows(station), $"the {kind} recipe page opening", 2);
        Require(Shows(station), $"Clicking the {kind} must open its recipe cards.");
        var recipes = RecipeBoardRecipes.Where(pair => pair.Recipe.Station == kind).ToArray();
        foreach (var book in recipes.Select(pair => pair.Recipe.Schematic).OfType<string>().Distinct())
            await LearnRecipeSchematic(book);
        var ids = recipes.Select(pair => pair.Id);
        await WaitForRecipeCardLayout(ids);
        RequireRecipeCardsFit(ids);
        foreach (var recipe in recipes.Select(pair => pair.Recipe).Where(recipe => recipe.Tool != "").DistinctBy(recipe => (recipe.Tool, recipe.Tier))) {
            string tool = world.Data.PlainestTool(recipe.Tool, recipe.Tier, kind);
            if (Hosted.Carried(tool) == 0) Give(Hosted, tool);
            if (world.Data.FixedTool(kind, recipe.Tool) != null)
                Require(Hosted.SlotTool(station, tool), $"The {kind} must accept its {tool}.");
        }
        await Until(() => recipes.All(pair => world.HasToolFor(world.Find(station.Id), pair.Recipe)),
            $"the window receiving the {kind}'s tools", 2);
        await WaitForRecipeCardLayout(ids);
        RequireRecipeCardsFit(ids);
        if (kind == ThingKind.Bench) {
            var bricks = Named("craft_stone_brick")!;
            Require(bricks.FindChild("recipe_name", true, false) is Label { Text: "Stone bricks" },
                "The bench's stone brick card must say Stone bricks.");
            Require(bricks.FindChild("byproduct", true, false) is TextureRect { Visible: true } byproduct && byproduct.Texture == Icons.Of("gravel"),
                "The Stone bricks card must show gravel as a byproduct.");
        }
        await CloseStation(station);
    }
}
