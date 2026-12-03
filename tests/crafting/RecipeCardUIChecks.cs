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
        foreach (var kind in StationRecipes.Select(pair => pair.Recipe.Station!.Value).Distinct())
            await TestClean(() => CheckStationRecipeCardsFit(kind), name: $"{nameof(CheckStationRecipeCardsFit)}({kind})");
    }

    private async Task CheckHandRecipeCardsFit() {
        EmptyBackpack(Hosted);
        await KeyStroke(Key.C); await Frames(5);
        Require(panel.Page == Page.Craft, "C must open the hand recipe cards.");
        RequireRecipeCardsFit(world.HandRecipes);
        foreach (string tool in new[] { "steel_chisel", "mortar" }) Give(Hosted, tool);
        await Until(() => Named("craft_flour")?.FindChild("inputs", true, false) is Control { Visible: true },
            "the hand recipe cards showing ingredients after their tools arrive", 2);
        await Frames(5);
        RequireRecipeCardsFit(world.HandRecipes);
        EmptyBackpack(Hosted); await CloseWithEsc();
    }

    private async Task CheckStationRecipeCardsFit(ThingKind kind) {
        EmptyBackpack(Hosted);
        var station = Hosted.Add(kind, Hosted.Player + new Vector2(1, 0));
        await ClickOn(station); await Frames(5);
        Require(Shows(station), $"Clicking the {kind} must open its recipe cards.");
        var recipes = StationRecipes.Where(pair => pair.Recipe.Station == kind).ToArray();
        var ids = recipes.Select(pair => pair.Id);
        RequireRecipeCardsFit(ids);
        if (kind == ThingKind.Bench) {
            Give(Hosted, "steel_hammer");
            await Until(() => Named("craft_nettle_rope")?.FindChild("lacks", true, false) is Label { Text: "Steel hammer will damage the fibers." },
                "the nettle rope showing its steel hammer warning", 2);
            await Frames(5);
            RequireRecipeCardsFit(ids);
        }
        foreach (var recipe in recipes.Select(pair => pair.Recipe).Where(recipe => recipe.Tool != "").DistinctBy(recipe => (recipe.Tool, recipe.Tier))) {
            string tool = world.Data.PlainestTool(recipe.Tool, recipe.Tier, kind);
            if (Hosted.Carried(tool) == 0) Give(Hosted, tool);
            if (world.Data.FixedTool(kind, recipe.Tool) != null)
                Require(Hosted.SlotTool(station, tool), $"The {kind} must accept its {tool}.");
        }
        await Until(() => ids.All(id => Named($"craft_{id}")?.FindChild("inputs", true, false) is Control { Visible: true }),
            $"the {kind}'s recipe cards showing every recipe's ingredients", 2);
        await Frames(5);
        RequireRecipeCardsFit(ids);
        if (kind == ThingKind.Bench) {
            var bricks = Named("craft_stone_brick")!;
            Require(bricks.FindChildren("*", "Label", true, false).OfType<Label>().Any(label => label.Text == "Stone bricks"),
                "The bench's stone brick card must say Stone bricks.");
            Require(bricks.FindChild("byproduct", true, false) is TextureRect { Visible: true } byproduct && byproduct.Texture == Icons.Of("gravel"),
                "The Stone bricks card must show gravel as a byproduct.");
        }
        await CloseStation(station);
    }
}
