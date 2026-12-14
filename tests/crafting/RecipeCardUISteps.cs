using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Reads a supplied schematic so the open board gains its gated recipes.</summary>
    private async Task LearnRecipeSchematic(string book) {
        if (Hosted.Schematics.HasRead(book)) return;
        foreach (var id in world.Data.Recipes.Where(pair => pair.Value.Schematic == book).Select(pair => pair.Key))
            Require(Named($"craft_{id}") == null, $"The recipe {id} should stay off the board before its schematic is read.");
        Give(Hosted, book);
        TemporarilyDiscover(Hosted, book);
        Hosted.Schematics.Read(book);
        await Until(() => world.Schematics.HasRead(book), "the settlement’s reading reaching the recipe board", 2);
    }

    /// <summary>Clicks a station's recipe card and waits for the station and its slots to show that recipe.</summary>
    private async Task SelectStationRecipe(Thing station, string id) {
        string output = world.Data.Recipes[id].Output;
        await Click($"craft_{id}");
        await Until(() => Hosted.Selected(station) == id && world.Selected(Shown(station)) == id && Named($"output_{output}") != null && panel.Details.Visible,
            $"the station showing the slots and details of {id}", 2);
    }

    /// <summary>Checks that the attempted selection opened the recipe's details and shook the previous recipe's slots.</summary>
    private async Task ExpectStationSelectionBlocked(Thing station, string attempted, string current, string detailsTitle) {
        int shakes = ProcessRow.ShakesBegun;
        await Click($"craft_{attempted}");
        await Until(() => panel.Details.Shown?.FindChild("tooltip_title", true, false) is Label title && title.Text == detailsTitle
            && ProcessRow.ShakesBegun > shakes, $"{attempted} showing its details and shaking the occupied slots", 2);
        Require(Hosted.Selected(station) == current && Hosted.Waiting(station, attempted) == 0,
            $"The station must keep {current} selected without queueing {attempted}.");
    }

    /// <summary>The number shown on the Craft button, or nothing while no batches are waiting.</summary>
    private string CraftButtonQueueCount() => (Named("craft_button")?.FindChild("queued", true, false) as Label)?.Text ?? "";

    /// <summary>Waits for Godot to size the names within the cards it has added to the recipe board.</summary>
    private async Task WaitForRecipeCardLayout(IEnumerable<string> recipes) =>
        await Until(() => recipes.All(id => Named($"craft_{id}") is { } card
            && card.FindChild("recipe_name", true, false) is Label name
            && name.GetGlobalRect().HasArea()
            && Mathf.Abs(name.GetGlobalRect().GetCenter().Y - card.GetGlobalRect().GetCenter().Y) <= 1),
            "the recipe cards laying out their names", 2);

    /// <summary>Reads the drawn controls of each recipe card, including cards further down the scroll area.</summary>
    private void RequireRecipeCardsFit(IEnumerable<string> recipes) {
        foreach (string id in recipes) {
            var card = Named($"craft_{id}");
            Require(card != null, $"The card for {id} must show on its recipe board.");
            var bounds = card.GetGlobalRect();
            var product = card.FindChild("product", true, false) as TextureRect;
            Require(product is { Visible: true, Texture: not null }, $"The card for {id} must show its product icon.");
            var content = card.FindChildren("*", "Label", true, false).Concat(card.FindChildren("*", "TextureRect", true, false))
                .OfType<Control>().Where(c => c.IsVisibleInTree() && c.Name != "queued" && c.Name != "kept");
            foreach (var part in content) {
                Require(bounds.Grow(-4).Encloses(part.GetGlobalRect()),
                    $"The card for {id} must keep {part.Name} inside its rim. Card {bounds}, content {part.GetGlobalRect()}.");
                if (part is Label label)
                    Require(label.GetVisibleLineCount() == label.GetLineCount(), $"The card for {id} must show all of '{label.Text}'.");
            }
            Require(Mathf.Abs(product.GetGlobalRect().GetCenter().Y - bounds.GetCenter().Y) <= 1,
                $"The card for {id} must center its product icon vertically.");
            var name = card.FindChild("recipe_name", true, false) as Label;
            Require(name is { Visible: true }, $"The card for {id} must show its name.");
            Require(Mathf.Abs(name.GetGlobalRect().GetCenter().Y - bounds.GetCenter().Y) <= 1, $"The card for {id} must center its name vertically.");
            Require(card.FindChild("inputs", true, false) == null && card.FindChild("lacks", true, false) == null, $"The card for {id} must leave what it takes and the tool it lacks to its popup.");
        }
    }
}
